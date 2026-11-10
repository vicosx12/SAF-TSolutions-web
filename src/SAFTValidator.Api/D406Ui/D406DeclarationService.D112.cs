using System.Globalization;
using FirebirdSql.Data.FirebirdClient;
using SAFTValidator.Application.Declarations;
namespace SAFTValidator.Api.D406Ui;

public sealed record D112Row(string TaxType, string Denumire, decimal Datorata, decimal Deductibila, decimal Scutita, decimal DePlata,
    decimal DePlataG, decimal DePlataGD, decimal DePlataP, decimal DePlataPD, decimal DatorataG, string Explicatie, string Cui, string Luna, string An,
    bool Saft, bool Anterioara);
public sealed record D112Result(IReadOnlyList<string> Files, IReadOnlyList<D112Row> Rows);

public sealed partial class D406DeclarationService
{
    /// <summary>
    /// Desktop D112 page (saft_import_declaratii.prg): angajatorA rows of the current (D112) and previous-month (D112A) declarations,
    /// matched with GL tax lines on 4xx accounts and payment lines by TaxType. 421 is skipped; prefixes match as with SET EXACT OFF.
    /// </summary>
    private async Task<D112Result> D112UncachedAsync(Guid runId, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        await EnsureSchemaAsync(c, ct);
        var header = await HeaderAsync(c, runId, ct);
        var run = runId.ToString();
        static decimal N(string v) => decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0m;
        static string S(FbDataReader r, int i) => r.IsDBNull(i) ? "" : r.GetString(i).Trim();
        static decimal M(FbDataReader r, int i) => r.IsDBNull(i) ? 0m : Convert.ToDecimal(r.GetValue(i));

        var files = new List<string>();
        var rows = new List<(string TaxType, decimal Dat, decimal Ded, decimal Scu, decimal Plata, string Cui, string Luna, string An, bool Ant)>();
        await using (var cmd = new FbCommand("SELECT KIND, FILE_NAME, CONTENT FROM D406_DECLARATION WHERE RUN_ID=@run AND KIND IN ('D112','D112A') ORDER BY KIND", c))
        {
            cmd.Parameters.AddWithValue("@run", run);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                files.Add(S(r, 1));
                var doc = DeclarationXml.Load(new MemoryStream((byte[])r.GetValue(2)));
                var h = DeclarationXml.Header(doc);
                foreach (var e in doc.Descendants().Where(x => x.Name.LocalName == "angajatorA"))
                {
                    // Desktop strips the "A_" attribute prefix before mapping codOblig/datorat/deductibil/scutit/plata.
                    string A(string name) => e.Attributes().FirstOrDefault(a =>
                    {
                        var n = a.Name.LocalName;
                        if (n.StartsWith("a_", StringComparison.OrdinalIgnoreCase)) n = n[2..];
                        return string.Equals(n, name, StringComparison.OrdinalIgnoreCase);
                    })?.Value ?? "";
                    rows.Add((A("codOblig").Trim(), N(A("datorat")), N(A("deductibil")), N(A("scutit")), N(A("plata")), h.Cui, h.Luna, h.An, S(r, 0) == "D112A"));
                }
            }
        }

        static string Key(string an, string luna, string type) => $"{an}{(int.TryParse(luna, out var m) ? m : 0):00}{type}";
        var index = new Dictionary<string, int>();
        for (var i = 0; i < rows.Count; i++) index.TryAdd(Key(rows[i].An, rows[i].Luna, rows[i].TaxType), i);
        var prev = header.Start.AddMonths(-1);
        string Previous(string type) => Key(prev.Year.ToString("0000"), prev.Month.ToString(), type);
        string Current(string type) => Key(header.Start.Year.ToString("0000"), header.Start.Month.ToString(), type);
        var types = rows.Select(x => x.TaxType).ToHashSet();
        var plataG = new decimal[rows.Count]; var plataP = new decimal[rows.Count]; var datG = new decimal[rows.Count];

        if (types.Count > 0)
        {
            await using (var cmd = new FbCommand(@"SELECT t.TAX_TYPE,l.ACCOUNT_ID,l.DEBIT_AMOUNT,l.CREDIT_AMOUNT FROM D406_GL_TAX_INFORMATION t
JOIN D406_GL_LINE l ON l.RUN_ID=t.RUN_ID AND l.SOURCE_ORDINAL=t.GL_LINE_SOURCE_ORDINAL WHERE t.RUN_ID=@run AND l.ACCOUNT_ID STARTING WITH '4'", c))
            {
                cmd.Parameters.AddWithValue("@run", run);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    var type = S(r, 0);
                    if (!types.Contains(type) || S(r, 1).StartsWith("421", StringComparison.Ordinal)) continue;
                    var debit = M(r, 2); var credit = M(r, 3);
                    // D = payment of the previous month, C = amount owed for the current month.
                    if (debit != 0 && credit == 0) { if (index.TryGetValue(Previous(type), out var a)) plataG[a] += debit; }
                    else if (credit != 0 && debit == 0 && index.TryGetValue(Current(type), out var b)) datG[b] += credit;
                }
            }
            await using (var cmd = new FbCommand("SELECT TAX_TYPE,ACCOUNT_ID,DEBIT_CREDIT_IND,AMOUNT FROM D406_PAYMENT_LINE WHERE RUN_ID=@run", c))
            {
                cmd.Parameters.AddWithValue("@run", run);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    var type = S(r, 0);
                    if (!types.Contains(type) || S(r, 1).StartsWith("421", StringComparison.Ordinal)) continue;
                    // Payments carry the indicator reversed: C is a payment of the previous month.
                    if (S(r, 2).StartsWith('C') && index.TryGetValue(Previous(type), out var a)) plataP[a] += M(r, 3);
                }
            }
        }

        var names = new Dictionary<string, string>();
        await using (var cmd = new FbCommand("SELECT TAX_TYPE, DESCRIPTION FROM D406_TAX_CODE WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL", c))
        {
            cmd.Parameters.AddWithValue("@run", run);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) if (S(r, 1).Length > 0) names.TryAdd(S(r, 0), S(r, 1));
        }

        var result = rows.Select((x, i) =>
        {
            // Differences are computed only for the previous-month declaration (WHERE !SAFT AND Anterioara).
            var gd = x.Ant ? x.Plata - plataG[i] : 0m;
            var pd = x.Ant ? x.Plata - plataP[i] : 0m;
            var expl = (Math.Abs(gd) > 1 ? "#DPGD" : "") + (Math.Abs(pd) > 1 ? "#DPPD" : "");
            return new D112Row(x.TaxType, names.GetValueOrDefault(x.TaxType, ""), x.Dat, x.Ded, x.Scu, x.Plata, plataG[i], gd, plataP[i], pd, datG[i],
                expl, x.Cui, x.Luna, x.An, false, x.Ant);
        }).ToList();
        return new(files, result);
    }
}
