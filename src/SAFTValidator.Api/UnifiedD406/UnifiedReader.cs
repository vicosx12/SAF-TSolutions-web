using System.Data;
using System.Globalization;
using FirebirdSql.Data.FirebirdClient;

namespace SAFTValidator.Api.UnifiedD406;

public static class UnifiedReader
{
    private sealed record Module(string Label, string Table, string Order, string? Fixed,
        string? Detail, string? Parent, string[] Columns, string[] Sums);
    private static readonly Dictionary<string, Module> Modules = new(StringComparer.Ordinal)
    {
        ["accounts"] = new("Conturi","D406_ACCOUNT","ACCOUNT_ID",null,null,null,["SOURCE_ORDINAL","ACCOUNT_ID","DESCRIPTION","STANDARD_ACCOUNT_ID","ACCOUNT_TYPE","OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"],["OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"]),
        ["customers"] = new("Clienți","D406_PARTY","PARTY_ID","PARTY_KIND='Customer'",null,null,["SOURCE_ORDINAL","PARTY_KIND","PARTY_ID","ACCOUNT_ID","REGISTRATION_NO","NAME","OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"],["OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"]),
        ["suppliers"] = new("Furnizori","D406_PARTY","PARTY_ID","PARTY_KIND='Supplier'",null,null,["SOURCE_ORDINAL","PARTY_KIND","PARTY_ID","ACCOUNT_ID","REGISTRATION_NO","NAME","OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"],["OPENING_DEBIT","OPENING_CREDIT","CLOSING_DEBIT","CLOSING_CREDIT"]),
        ["taxes"] = new("Taxe","D406_TAX_CODE","TAX_CODE",null,null,null,["SOURCE_ORDINAL","TAX_TYPE","TAX_CODE","DESCRIPTION","PERCENTAGE","COUNTRY","STANDARD_TAX_CODE"],[]),
        ["uoms"] = new("Unități de măsură","D406_UOM","UOM_CODE",null,null,null,["SOURCE_ORDINAL","UOM_CODE","DESCRIPTION"],[]),
        ["products"] = new("Produse","D406_PRODUCT","PRODUCT_CODE",null,null,null,["SOURCE_ORDINAL","PRODUCT_CODE","DESCRIPTION","COMMODITY_CODE","UOM_BASE","UOM_STANDARD","CONVERSION_FACTOR"],[]),
        ["ledger"] = new("Registru contabil","(SELECT h.*,(SELECT COALESCE(SUM(l.DEBIT_AMOUNT),0) FROM D406_GL_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.TRANSACTION_SOURCE_ORDINAL=h.SOURCE_ORDINAL) AS DEBIT_AMOUNT,(SELECT COALESCE(SUM(l.CREDIT_AMOUNT),0) FROM D406_GL_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.TRANSACTION_SOURCE_ORDINAL=h.SOURCE_ORDINAL) AS CREDIT_AMOUNT,(SELECT COALESCE(SUM(l.TAX_AMOUNT),0) FROM D406_GL_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.TRANSACTION_SOURCE_ORDINAL=h.SOURCE_ORDINAL) AS TAX_AMOUNT FROM D406_GL_TRANSACTION h)","TRANSACTION_ID",null,"ledger-lines",null,["SOURCE_ORDINAL","TRANSACTION_ID","PERIOD_NO","PERIOD_YEAR","TRANSACTION_DATE","DESCRIPTION","SYSTEM_ENTRY_DATE","GL_POSTING_DATE","CUSTOMER_ID","SUPPLIER_ID","DEBIT_AMOUNT","CREDIT_AMOUNT","TAX_AMOUNT"],["DEBIT_AMOUNT","CREDIT_AMOUNT","TAX_AMOUNT"]),
        ["sales"] = new("Facturi vânzări","(SELECT h.*,(SELECT COALESCE(SUM(l.LINE_AMOUNT),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_SOURCE_ORDINAL=h.SOURCE_ORDINAL AND l.SIDE=h.SIDE) AS LINE_AMOUNT,(SELECT COALESCE(SUM(l.TAX_BASE),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_SOURCE_ORDINAL=h.SOURCE_ORDINAL AND l.SIDE=h.SIDE) AS TAX_BASE,(SELECT COALESCE(SUM(l.TAX_AMOUNT),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_SOURCE_ORDINAL=h.SOURCE_ORDINAL AND l.SIDE=h.SIDE) AS TAX_AMOUNT FROM D406_INVOICE h)","INVOICE_NO","SIDE='Sales'","sales-lines",null,["SOURCE_ORDINAL","SIDE","INVOICE_NO","PARTY_ID","ACCOUNT_ID","INVOICE_DATE","INVOICE_TYPE","SELF_BILLING","LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"],["LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"]),
        ["purchases"] = new("Facturi achiziții","(SELECT h.*,(SELECT COALESCE(SUM(l.LINE_AMOUNT),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_SOURCE_ORDINAL=h.SOURCE_ORDINAL AND l.SIDE=h.SIDE) AS LINE_AMOUNT,(SELECT COALESCE(SUM(l.TAX_BASE),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_SOURCE_ORDINAL=h.SOURCE_ORDINAL AND l.SIDE=h.SIDE) AS TAX_BASE,(SELECT COALESCE(SUM(l.TAX_AMOUNT),0) FROM D406_INVOICE_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.INVOICE_SOURCE_ORDINAL=h.SOURCE_ORDINAL AND l.SIDE=h.SIDE) AS TAX_AMOUNT FROM D406_INVOICE h)","INVOICE_NO","SIDE='Purchase'","purchase-lines",null,["SOURCE_ORDINAL","SIDE","INVOICE_NO","PARTY_ID","ACCOUNT_ID","INVOICE_DATE","INVOICE_TYPE","SELF_BILLING","LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"],["LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"]),
        ["payments"] = new("Plăți","(SELECT h.*,(SELECT COALESCE(SUM(l.AMOUNT),0) FROM D406_PAYMENT_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.PAYMENT_SOURCE_ORDINAL=h.SOURCE_ORDINAL) AS AMOUNT,(SELECT COALESCE(SUM(l.TAX_AMOUNT),0) FROM D406_PAYMENT_LINE l WHERE l.RUN_ID=h.RUN_ID AND l.PAYMENT_SOURCE_ORDINAL=h.SOURCE_ORDINAL) AS TAX_AMOUNT FROM D406_PAYMENT h)","PAYMENT_REF_NO",null,"payment-lines",null,["SOURCE_ORDINAL","PAYMENT_REF_NO","TRANSACTION_DATE","PAYMENT_METHOD","DESCRIPTION","AMOUNT","TAX_AMOUNT"],["AMOUNT","TAX_AMOUNT"]),
        ["ledger-lines"] = new("Linii contabile","D406_GL_LINE","RECORD_ID",null,null,"TRANSACTION_SOURCE_ORDINAL",["SOURCE_ORDINAL","TRANSACTION_SOURCE_ORDINAL","TRANSACTION_ID","RECORD_ID","ACCOUNT_ID","CUSTOMER_ID","SUPPLIER_ID","DESCRIPTION","DEBIT_AMOUNT","CREDIT_AMOUNT","CURRENCY_CODE","CURRENCY_AMOUNT","TAX_TYPE","TAX_CODE","TAX_AMOUNT"],["DEBIT_AMOUNT","CREDIT_AMOUNT","TAX_AMOUNT"]),
        ["sales-lines"] = new("Linii vânzări","D406_INVOICE_LINE","LINE_NO","SIDE='Sales'",null,"INVOICE_SOURCE_ORDINAL",["SOURCE_ORDINAL","INVOICE_SOURCE_ORDINAL","SIDE","INVOICE_NO","LINE_NO","ACCOUNT_ID","PRODUCT_CODE","QUANTITY","UNIT_PRICE","TAX_POINT_DATE","DESCRIPTION","LINE_AMOUNT","DEBIT_CREDIT_IND","TAX_TYPE","TAX_CODE","TAX_PERCENTAGE","TAX_BASE","TAX_AMOUNT"],["LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"]),
        ["purchase-lines"] = new("Linii achiziții","D406_INVOICE_LINE","LINE_NO","SIDE='Purchase'",null,"INVOICE_SOURCE_ORDINAL",["SOURCE_ORDINAL","INVOICE_SOURCE_ORDINAL","SIDE","INVOICE_NO","LINE_NO","ACCOUNT_ID","PRODUCT_CODE","QUANTITY","UNIT_PRICE","TAX_POINT_DATE","DESCRIPTION","LINE_AMOUNT","DEBIT_CREDIT_IND","TAX_TYPE","TAX_CODE","TAX_PERCENTAGE","TAX_BASE","TAX_AMOUNT"],["LINE_AMOUNT","TAX_BASE","TAX_AMOUNT"]),
        ["payment-lines"] = new("Linii plăți","D406_PAYMENT_LINE","LINE_NO",null,null,"PAYMENT_SOURCE_ORDINAL",["SOURCE_ORDINAL","PAYMENT_SOURCE_ORDINAL","PAYMENT_REF_NO","LINE_NO","ACCOUNT_ID","CUSTOMER_ID","SUPPLIER_ID","DEBIT_CREDIT_IND","AMOUNT","TAX_TYPE","TAX_CODE","TAX_AMOUNT"],["AMOUNT","TAX_AMOUNT"]),
    };

    public static async Task<UnifiedPage> ReadAsync(Guid runId, string module, int? skip,
        int? take, string? search, string? parent, IConfiguration config, CancellationToken ct)
    {
        if (!Modules.TryGetValue(module, out var m)) throw new ArgumentException("Modul necunoscut.");
        int offset = skip ?? 0, size = take ?? 50;
        if (offset < 0 || size < 1 || size > 500 || offset > int.MaxValue - size)
            throw new ArgumentOutOfRangeException(nameof(skip));
        if (m.Parent is not null && string.IsNullOrEmpty(parent))
            throw new ArgumentException("Selecteaza antetul.");
        string cs = Environment.GetEnvironmentVariable("FB_TEST_CONNECTION")
            ?? config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Firebird connection missing");
        await using var c = new FbConnection(cs);
        await c.OpenAsync(ct);
        // A single snapshot keeps COUNT, SUM and page mutually consistent.
        await using var tx = await c.BeginTransactionAsync(IsolationLevel.Snapshot, ct);
        await ValidateAsync(c, (FbTransaction)tx, runId, ct);
        string filter = "RUN_ID=@run";
        if (m.Fixed is not null) filter += " AND " + m.Fixed;
        if (m.Parent is not null) filter += " AND " + m.Parent + "=@parent";
        if (!string.IsNullOrWhiteSpace(search))
            filter += " AND (" + string.Join(" OR ", m.Columns.Select(x =>
                "CAST(" + x + " AS VARCHAR(2048)) CONTAINING @search")) + ")";
        void Bind(FbCommand cmd)
        {
            cmd.Parameters.Add("@run", FbDbType.Char, 36).Value = runId.ToString("D");
            if (m.Parent is not null) cmd.Parameters.Add("@parent", FbDbType.BigInt).Value = ParseParent(parent);
            if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@search", search);
        }
        var totals = new Dictionary<string, string>();
        string aggregate = "COUNT(*)" + string.Concat(m.Sums.Select(x => ",COALESCE(SUM(" + x + "),0)"));
        int count;
        await using (var cmd = new FbCommand("SELECT " + aggregate + " FROM " + m.Table + " WHERE " + filter, c, tx))
        {
            Bind(cmd);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            await r.ReadAsync(ct);
            count = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
            for (int i = 0; i < m.Sums.Length; i++)
                totals[m.Sums[i]] = Convert.ToDecimal(r.GetValue(i + 1), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture);
        }
        var rows = new List<UnifiedRow>();
        await using (var cmd = new FbCommand("SELECT " + string.Join(",", m.Columns) +
            " FROM " + m.Table + " WHERE " + filter + " ORDER BY " + m.Order +
            ",ID ROWS @first TO @last", c, tx))
        {
            Bind(cmd);
            cmd.Parameters.AddWithValue("@first", offset + 1);
            cmd.Parameters.AddWithValue("@last", offset + size);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var row = new UnifiedRow();
                for (int i = 0; i < r.FieldCount; i++)
                {
                    object? value = r.IsDBNull(i) ? null : r.GetValue(i);
                    row[m.Columns[i]] = value is decimal d ? d.ToString(CultureInfo.InvariantCulture) : value;
                }
                rows.Add(row);
            }
        }
        await tx.CommitAsync(ct);
        return new UnifiedPage(runId, module, m.Columns, rows, count, totals, m.Detail, offset, size);
    }

    private static long ParseParent(string? parent) => long.TryParse(parent, NumberStyles.None,
        CultureInfo.InvariantCulture, out var ordinal) && ordinal > 0 ? ordinal :
        throw new ArgumentException("parent trebuie sa fie SOURCE_ORDINAL pozitiv, nu numarul documentului.");
    private static async Task ValidateAsync(FbConnection c, FbTransaction tx, Guid runId, CancellationToken ct)
    {
        await using var status = new FbCommand("SELECT STATUS FROM D406_IMPORT WHERE RUN_ID=@run",c,tx);
        status.Parameters.Add("@run",FbDbType.Char,36).Value=runId.ToString("D");
        var value=await status.ExecuteScalarAsync(ct);
        if(value is not string text || !string.Equals(text.Trim(),"Completed",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Importul nu exista sau nu este Completed.");
        foreach(var pair in new[]{("D406_GL_LINE","TRANSACTION_SOURCE_ORDINAL"),
            ("D406_INVOICE_LINE","INVOICE_SOURCE_ORDINAL"),("D406_PAYMENT_LINE","PAYMENT_SOURCE_ORDINAL"),
            ("D406_GL_TRANSACTION","SOURCE_ORDINAL"),("D406_INVOICE","SOURCE_ORDINAL"),("D406_PAYMENT","SOURCE_ORDINAL")})
        {
            await using var cmd=new FbCommand("SELECT COUNT(*) FROM RDB$RELATION_FIELDS WHERE RDB$RELATION_NAME=@table AND RDB$FIELD_NAME=@field",c,tx);
            cmd.Parameters.Add("@table",FbDbType.VarChar,63).Value=pair.Item1;
            cmd.Parameters.Add("@field",FbDbType.VarChar,63).Value=pair.Item2;
            if(Convert.ToInt32(await cmd.ExecuteScalarAsync(ct),CultureInfo.InvariantCulture)!=1)
                throw new InvalidOperationException("Schema fara legatura raw: "+pair.Item1+"."+pair.Item2+". Nu se aplica migrari automat.");
        }
    }

    public static async Task<bool> ParentExistsAsync(Guid runId,string module,string ordinal,IConfiguration config,CancellationToken ct)
    {
        if(!Modules.TryGetValue(module,out var m) || m.Detail is null) return false;
        var cs=Environment.GetEnvironmentVariable("FB_TEST_CONNECTION") ?? config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Firebird connection missing");
        await using var c=new FbConnection(cs);await c.OpenAsync(ct);
        await using var cmd=new FbCommand("SELECT COUNT(*) FROM "+m.Table+" WHERE RUN_ID=@run AND SOURCE_ORDINAL=@parent"+
            (m.Fixed is null?"":" AND "+m.Fixed),c);
        cmd.Parameters.Add("@run",FbDbType.Char,36).Value=runId.ToString("D");
        cmd.Parameters.Add("@parent",FbDbType.BigInt).Value=ParseParent(ordinal);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct),CultureInfo.InvariantCulture)==1;
    }
}
