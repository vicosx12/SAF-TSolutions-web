using FirebirdSql.Data.FirebirdClient;
using Microsoft.Extensions.Configuration;
using SAFTValidator.Application.Declarations;
namespace SAFTValidator.Api.D406Ui;

public sealed record D300Result(string? FileName, D300Declaration? Declaration, IReadOnlyList<D300Row> Rows);
public sealed record DashboardModule(string Group, string Name, long? Records, long? Lines, int? Errors, string? Link, string? Failure = null);
public sealed record DashboardDeclaration(string Kind, string FileName, DateTime UploadedAt, string Cui, string Luna, string An, int Records);
public sealed record DashboardLogEntry(DateTime At, string Source, string Message);
public sealed record DashboardImport(string FileName, string Sha, long FileSize, string Status, string Stage, DateTime Started, DateTime? Completed, string Error,
    string RegistrationNo, string Currency, string PeriodStart, string PeriodEnd, string Software, string AuditVersion);
public sealed record DashboardGleTotals(GleXmlTotals? Xml, GleXmlTotals Calculated);
public sealed record DashboardData(DashboardImport Import, IReadOnlyList<DashboardModule> Modules, IReadOnlyList<DashboardDeclaration> Declarations,
    IReadOnlyList<DashboardLogEntry> Log, DashboardGleTotals? GleTotals);
public sealed record DeclarationSaved(string Kind, string Cui, string D406Cui, string Luna, string An, int Records);
public sealed record MasterFilesResult(IReadOnlyList<GlaRow> Accounts, PartnerResult Customers, PartnerResult Suppliers);
public sealed record InvoiceDeclarationsResult(string? D394File, string? D390File, InvoiceCorrelationResult Rows);

public sealed partial class D406DeclarationService(IConfiguration configuration)
{
    public const int MaxBytes = 20 * 1024 * 1024;
    private string ConnectionString => Environment.GetEnvironmentVariable("FB_TEST_CONNECTION")
        ?? configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("Firebird connection is not configured.");

    /// <summary>Validates like desktop Verificare (same CUI, month inside the D406 period) and replaces the run's declaration of that kind.</summary>
    public async Task<string> SaveAsync(Guid runId, string fileName, byte[] content, CancellationToken ct) => (await SaveDeclarationAsync(runId, fileName, content, ct)).Kind;

    public async Task<DeclarationSaved> SaveDeclarationAsync(Guid runId, string fileName, byte[] content, CancellationToken ct)
    {
        if (content.Length == 0 || content.Length > MaxBytes) throw new InvalidDataException("Fisier gol sau prea mare.");
        // ANAF PDFs carry the declaration XML; the extracted XML is what gets stored.
        if (DeclarationPdf.IsPdf(content)) content = DeclarationPdf.ExtractXml(content);
        var doc = DeclarationXml.Load(new MemoryStream(content));
        var declaration = DeclarationXml.Header(doc);
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var header = await HeaderAsync(c, runId, ct);
        if (declaration.Cui.Length > 0 && Cui(declaration.Cui) != Cui(header.Cui))
            throw new InvalidDataException($"Declaratie pentru alt CUI: {declaration.Cui} (D406: {header.Cui}).");
        if (!int.TryParse(declaration.Luna, out var month) || !int.TryParse(declaration.An, out var year))
            throw new InvalidDataException("Declaratia nu are luna/an.");
        var start = new DateOnly(year, month, 1);
        var kind = declaration.Kind;
        if (start < header.Start || start > header.End)
        {
            // Desktop accepts the D112 of the previous month as well (llAnterioara); it is kept next to the current one.
            if (kind == "D112" && start == header.Start.AddMonths(-1)) kind = "D112A";
            else throw new InvalidDataException($"Declaratie neluata in calcul: {declaration.Luna}.{declaration.An} nu este in perioada D406.");
        }
        await using var tx = await c.BeginTransactionAsync(ct);
        await using (var del = new FbCommand("DELETE FROM D406_DECLARATION WHERE RUN_ID=@run AND KIND=@kind", c, tx))
        { del.Parameters.AddWithValue("@run", runId.ToString()); del.Parameters.AddWithValue("@kind", kind); await del.ExecuteNonQueryAsync(ct); }
        await using (var ins = new FbCommand("INSERT INTO D406_DECLARATION (ID,RUN_ID,KIND,FILE_NAME,UPLOADED_AT,CONTENT) VALUES (@id,@run,@kind,@name,CURRENT_TIMESTAMP,@content)", c, tx))
        {
            ins.Parameters.AddWithValue("@id", Guid.NewGuid().ToString());
            ins.Parameters.AddWithValue("@run", runId.ToString());
            ins.Parameters.AddWithValue("@kind", kind);
            ins.Parameters.AddWithValue("@name", Path.GetFileName(fileName));
            ins.Parameters.AddWithValue("@content", content);
            await ins.ExecuteNonQueryAsync(ct);
        }
        await tx.CommitAsync(ct);
        Invalidate(runId);
        return new(kind, declaration.Cui, header.Cui, declaration.Luna, declaration.An, DeclarationXml.RecordCount(doc, kind));
    }

    private async Task<InvoiceDeclarationsResult> InvoiceCorrelationUncachedAsync(Guid runId, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        await HeaderAsync(c, runId, ct);
        var (f394, x394) = await DeclarationAsync(c, runId, "D394", ct);
        var (f390, x390) = await DeclarationAsync(c, runId, "D390", ct);
        var lines = new List<InvoiceLineInput>();
        await using (var cmd = new FbCommand(@"SELECT i.SIDE,i.PARTY_ID,p.NAME,l.TAX_CODE,l.TAX_PERCENTAGE,l.LINE_AMOUNT,l.TAX_AMOUNT,l.ACCOUNT_ID
FROM D406_INVOICE_LINE l JOIN D406_INVOICE i ON i.RUN_ID=l.RUN_ID AND i.SOURCE_ORDINAL=l.INVOICE_SOURCE_ORDINAL
-- A partner listed once per account (401/409...) must not repeat its invoice lines.
LEFT JOIN D406_PARTY p ON p.ID=(SELECT FIRST 1 p2.ID FROM D406_PARTY p2 WHERE p2.RUN_ID=i.RUN_ID AND p2.PARTY_ID=i.PARTY_ID AND p2.PARTY_KIND=CASE WHEN i.SIDE='Purchase' THEN 'Supplier' ELSE 'Customer' END ORDER BY p2.SOURCE_ORDINAL)
WHERE l.RUN_ID=@run ORDER BY i.SOURCE_ORDINAL,l.SOURCE_ORDINAL", c))
        {
            cmd.Parameters.AddWithValue("@run", runId.ToString());
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                string? S(int i) => r.IsDBNull(i) ? null : r.GetString(i);
                decimal? D(int i) => r.IsDBNull(i) ? null : Convert.ToDecimal(r.GetValue(i));
                lines.Add(new(S(0) == "Purchase", S(1), S(2), S(3), D(4), D(5), D(6), S(7)));
            }
        }
        var h394 = x394 is null ? null : DeclarationXml.Header(x394);
        var h390 = x390 is null ? null : DeclarationXml.Header(x390);
        var result = InvoiceCorrelation.Compute(h394, x394 is null ? [] : DeclarationXml.D394(x394), h390, x390 is null ? [] : DeclarationXml.D390(x390), lines, VatReference.Desktop);
        return new(f394, f390, result);
    }

    /// <summary>D406_MASTER_RECORD rows of one kind, in XML order. Runs imported before this table existed return no rows.</summary>
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> MasterRecordsAsync(Guid runId, string kind, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        return await MasterRecordsAsync(c, runId, kind, ct);
    }

    private static async Task<List<IReadOnlyDictionary<string, string>>> MasterRecordsAsync(FbConnection c, Guid runId, string kind, CancellationToken ct)
    {
        await SAFTValidator.Infrastructure.D406.D406SchemaInstaller.EnsureMasterRecordTableAsync(c, ct);
        var rows = new List<IReadOnlyDictionary<string, string>>();
        await using var cmd = new FbCommand("SELECT FIELDS FROM D406_MASTER_RECORD WHERE RUN_ID=@run AND KIND=@kind ORDER BY SOURCE_ORDINAL", c);
        cmd.Parameters.AddWithValue("@run", runId.ToString());
        cmd.Parameters.AddWithValue("@kind", kind);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var pairs = System.Text.Json.JsonSerializer.Deserialize<string[][]>(r.GetString(0)) ?? [];
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in pairs) if (p.Length == 2) row.TryAdd(p[0], p[1]);
            rows.Add(row);
        }
        return rows;
    }

    public async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> UomAsync(Guid runId, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var rows = new List<IReadOnlyDictionary<string, string>>();
        await using var cmd = new FbCommand("SELECT UOM_CODE, DESCRIPTION FROM D406_UOM WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL", c);
        cmd.Parameters.AddWithValue("@run", runId.ToString());
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            rows.Add(new Dictionary<string, string> { ["UnitOfMeasure"] = r.IsDBNull(0) ? "" : r.GetString(0).Trim(), ["Description"] = r.IsDBNull(1) ? "" : r.GetString(1).Trim() });
        return rows;
    }

    public async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ProductsAsync(Guid runId, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var rows = new List<IReadOnlyDictionary<string, string>>();
        await using var cmd = new FbCommand("SELECT PRODUCT_CODE, DESCRIPTION, COMMODITY_CODE, UOM_BASE, UOM_STANDARD, CONVERSION_FACTOR FROM D406_PRODUCT WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL", c);
        cmd.Parameters.AddWithValue("@run", runId.ToString());
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            string S(int i) => r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i), System.Globalization.CultureInfo.InvariantCulture)!.Trim();
            rows.Add(new Dictionary<string, string>
            {
                ["ProductCode"] = S(0), ["Description"] = S(1), ["ProductCommodityCode"] = S(2), ["UOMBase"] = S(3), ["UOMStandard"] = S(4),
                ["UOMToUOMBaseConversionFactor"] = r.IsDBNull(5) ? "" : Convert.ToDecimal(r.GetValue(5)).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture),
            });
        }
        return rows;
    }

    private async Task<TaxTableResult> TaxTableUncachedAsync(Guid runId, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var run = runId.ToString();
        static decimal Num(string? v) => decimal.TryParse(v, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0m;
        var codes = new List<TaxCodeInput>();
        var details = await MasterRecordsAsync(c, runId, "TaxCodeDetails", ct);
        if (details.Count > 0)
        {
            long nid = 0;
            foreach (var d in details)
                codes.Add(new(++nid, d.GetValueOrDefault("TaxType", ""), d.GetValueOrDefault("TaxCode", ""), d.GetValueOrDefault("Description", ""), Num(d.GetValueOrDefault("TaxPercentage")), Num(d.GetValueOrDefault("BaseRate"))));
        }
        else
        {
            // Runs imported before D406_MASTER_RECORD: no BaseRate available.
            await using var cmd = new FbCommand("SELECT TAX_TYPE, TAX_CODE, DESCRIPTION, PERCENTAGE FROM D406_TAX_CODE WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL", c);
            cmd.Parameters.AddWithValue("@run", run);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            long nid = 0;
            while (await r.ReadAsync(ct))
                codes.Add(new(++nid, r.IsDBNull(0) ? "" : r.GetString(0), r.IsDBNull(1) ? "" : r.GetString(1), r.IsDBNull(2) ? "" : r.GetString(2), r.IsDBNull(3) ? 0m : Convert.ToDecimal(r.GetValue(3)), 0m));
        }
        var lines = new List<GlTaxLine>();
        await using (var cmd = new FbCommand(@"SELECT t.TAX_TYPE, t.TAX_CODE, CASE WHEN COALESCE(l.CREDIT_AMOUNT,0)<>0 THEN 'C' WHEN COALESCE(l.DEBIT_AMOUNT,0)<>0 THEN 'D' ELSE '' END, " + EffectiveTaxBase + @", t.TAX_AMOUNT
FROM D406_GL_TAX_INFORMATION t JOIN D406_GL_LINE l ON l.RUN_ID=t.RUN_ID AND l.SOURCE_ORDINAL=t.GL_LINE_SOURCE_ORDINAL WHERE t.RUN_ID=@run", c))
        {
            cmd.Parameters.AddWithValue("@run", run);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                lines.Add(new(r.IsDBNull(0) ? "" : r.GetString(0), r.IsDBNull(1) ? "" : r.GetString(1), r.GetString(2), r.IsDBNull(3) ? 0m : Convert.ToDecimal(r.GetValue(3)), r.IsDBNull(4) ? 0m : Convert.ToDecimal(r.GetValue(4))));
        }
        return TaxTableCalculation.Compute(codes, lines, DateOnly.FromDateTime(DateTime.Today), VatReference.Desktop);
    }

    /// <summary>Desktop GeneralLedgerEntries page: transactions, lines and tax rows computed like saft_import_prelucrare.prg.</summary>
    private async Task<GleResult> GeneralLedgerEntriesUncachedAsync(Guid runId, CancellationToken ct) =>
        await GeneralLedgerEntriesAsync(runId, await MasterFilesAsync(runId, ct), ct);

    private async Task<GleResult> GeneralLedgerEntriesAsync(Guid runId, MasterFilesResult master, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        await SAFTValidator.Infrastructure.D406.D406SchemaInstaller.EnsureGleColumnsAsync(c, ct);
        var run = runId.ToString();
        async Task Read(string sql, Action<FbDataReader> row)
        {
            await using var cmd = new FbCommand(sql, c);
            cmd.Parameters.AddWithValue("@run", run);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) row(r);
        }
        static string S(FbDataReader r, int i) => r.IsDBNull(i) ? "" : r.GetString(i).Trim();
        static decimal D(FbDataReader r, int i) => r.IsDBNull(i) ? 0m : Convert.ToDecimal(r.GetValue(i));
        static int I(FbDataReader r, int i) => r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i));
        // The parser stores missing dates as DateOnly.MinValue.
        static DateOnly? Dt(FbDataReader r, int i) => r.IsDBNull(i) ? null : DateOnly.FromDateTime(Convert.ToDateTime(r.GetValue(i))) is var d && d.Year > 1 ? d : null;

        var currency = "";
        await Read("SELECT CURRENCY_CODE FROM D406_HEADER WHERE RUN_ID=@run", r => currency = S(r, 0));
        var transactions = new List<GleTransactionInput>();
        await Read(@"SELECT SOURCE_ORDINAL,TRANSACTION_ID,JOURNAL_ID,PERIOD_NO,PERIOD_YEAR,TRANSACTION_DATE,SYSTEM_ENTRY_DATE,GL_POSTING_DATE,CUSTOMER_ID,SUPPLIER_ID
FROM D406_GL_TRANSACTION WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL", r =>
            transactions.Add(new(Convert.ToInt64(r.GetValue(0)), S(r, 1), S(r, 2), I(r, 3), I(r, 4), Dt(r, 5), Dt(r, 6), Dt(r, 7), S(r, 8), S(r, 9))));
        var lines = new List<GleLineInput>();
        await Read(@"SELECT SOURCE_ORDINAL,TRANSACTION_SOURCE_ORDINAL,TRANSACTION_ID,RECORD_ID,ACCOUNT_ID,CUSTOMER_ID,SUPPLIER_ID,DESCRIPTION,
DEBIT_AMOUNT,CREDIT_AMOUNT,CURRENCY_CODE,CURRENCY_AMOUNT,EXCHANGE_RATE FROM D406_GL_LINE WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL", r =>
            lines.Add(new(Convert.ToInt64(r.GetValue(0)), Convert.ToInt64(r.GetValue(1)), S(r, 2), S(r, 3), S(r, 4), S(r, 5), S(r, 6), S(r, 7),
                D(r, 8), D(r, 9), S(r, 10), D(r, 11), D(r, 12))));
        var taxes = new List<GleTaxInput>();
        await Read(@"SELECT GL_LINE_SOURCE_ORDINAL,TAX_TYPE,TAX_CODE,TAX_PERCENTAGE,TAX_BASE,TAX_AMOUNT FROM D406_GL_TAX_INFORMATION
WHERE RUN_ID=@run ORDER BY GL_LINE_SOURCE_ORDINAL,TAX_INFORMATION_ORDINAL", r =>
            taxes.Add(new(Convert.ToInt64(r.GetValue(0)), S(r, 1), S(r, 2), r.IsDBNull(3) ? null : Convert.ToDecimal(r.GetValue(3)), D(r, 4), D(r, 5))));

        var totals = await MasterRecordsAsync(c, runId, "GeneralLedgerEntriesTotals", ct);
        GleXmlTotals? xml = null;
        if (totals.Count > 0)
        {
            decimal V(string k) => totals.Select(t => t.GetValueOrDefault(k)).FirstOrDefault(v => v is not null) is { } v
                && decimal.TryParse(v, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0m;
            xml = new(V("NumberOfEntries"), V("TotalDebit"), V("TotalCredit"));
        }

        static IReadOnlyDictionary<string, string> Names(PartnerResult p) =>
            p.Rows.Where(r => !r.Missing).GroupBy(r => r.PartyId).ToDictionary(g => g.Key, g => g.First().Denumire);
        static HashSet<(string, string)> Missing(PartnerResult p) => p.Rows.Where(r => r.Missing).Select(r => (r.AccountId, r.PartyId)).ToHashSet();
        static HashSet<(string, string)> Duplicates(PartnerResult p) =>
            p.Rows.GroupBy(r => (r.AccountId, r.PartyId)).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var partners = new GlePartners(Names(master.Customers), Names(master.Suppliers), Missing(master.Customers), Missing(master.Suppliers),
            Duplicates(master.Customers), Duplicates(master.Suppliers));
        var accounts = master.Accounts.Where(a => !a.LipsaCont).Select(a => a.AccountId).ToHashSet(StringComparer.Ordinal);
        return GeneralLedgerEntriesCalculation.Compute(transactions, lines, taxes, xml, currency, accounts, partners, VatReference.Desktop);
    }

    /// <summary>
    /// Desktop D406 dashboard (__completez_* in saft2_declaratie.scx): RECCOUNT of each processed cursor, header/line counts and
    /// rows with a non-empty Explicatie. Errors stay null where the desktop check is not ported yet.
    /// </summary>
    public async Task<DashboardData> DashboardAsync(Guid runId, CancellationToken ct)
    {
        var run = runId.ToString();
        var modules = new List<DashboardModule>();
        var log = new List<DashboardLogEntry>();
        var declarations = new List<DashboardDeclaration>();
        var failures = new Dictionary<string, string>(StringComparer.Ordinal);
        DashboardImport? import = null;
        await using (var c = new FbConnection(ConnectionString))
        {
            await c.OpenAsync(ct);
            await EnsureSchemaAsync(c, ct);
            await SAFTValidator.Infrastructure.D406.D406SchemaInstaller.EnsureMasterRecordTableAsync(c, ct);
            await using (var cmd = new FbCommand(@"SELECT i.*, h.REGISTRATION_NO AS H_REG, h.CURRENCY_CODE AS H_CUR, h.PERIOD_START AS H_PS, h.PERIOD_START_YEAR AS H_PSY,
h.PERIOD_END AS H_PE, h.PERIOD_END_YEAR AS H_PEY, h.SOFTWARE_ID AS H_SW, h.SOFTWARE_VERSION AS H_SWV, h.AUDIT_VERSION AS H_AV
FROM D406_IMPORT i LEFT JOIN D406_HEADER h ON h.RUN_ID=i.RUN_ID WHERE i.RUN_ID=@run", c))
            {
                cmd.Parameters.AddWithValue("@run", run);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                if (!await r.ReadAsync(ct)) throw new InvalidOperationException("RunId not found.");
                var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < r.FieldCount; i++) row[r.GetName(i).Trim()] = r.IsDBNull(i) ? null : r.GetValue(i);
                string Txt(string k) => Convert.ToString(row.GetValueOrDefault(k), System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? "";
                long Num(string k) => row.GetValueOrDefault(k) is { } v ? Convert.ToInt64(v) : 0;
                DateTime? When(string k) => row.GetValueOrDefault(k) is { } v ? Convert.ToDateTime(v) : null;
                import = new(Txt("FILE_NAME"), Txt("FILE_SHA256"), Num("FILE_SIZE"), Txt("STATUS"), Txt("STAGE"), When("STARTED_AT") ?? DateTime.MinValue, When("COMPLETED_AT"),
                    Txt("ERROR_TEXT"), Txt("H_REG"), Txt("H_CUR"), $"{Txt("H_PS")}/{Txt("H_PSY")}", $"{Txt("H_PE")}/{Txt("H_PEY")}", $"{Txt("H_SW")} {Txt("H_SWV")}".Trim(), Txt("H_AV"));
                log.Add(new(import.Started, "SAFT_Import", $"se proceseaza: {import.FileName} ({import.FileSize:N0} octeti, SHA-256 {(import.Sha.Length > 12 ? import.Sha[..12] : import.Sha)}...)"));
                log.Add(new(import.Started, "Header", $"RegistrationNumber: {import.RegistrationNo} · Perioada {import.PeriodStart} – {import.PeriodEnd} · Moneda {import.Currency} · {import.Software}"));
                foreach (var (col, tag) in new[] { ("ACCOUNTS_COUNT", "Account"), ("CUSTOMERS_COUNT", "Customer"), ("SUPPLIERS_COUNT", "Supplier"), ("TAX_CODES_COUNT", "TaxTableEntry"),
                    ("UOMS_COUNT", "UOMTableEntry"), ("PRODUCTS_COUNT", "Product"), ("TRANSACTIONS_COUNT", "Transaction"), ("TRANSACTION_LINES_COUNT", "TransactionLine"),
                    ("SALES_INVOICES_COUNT", "SalesInvoice"), ("PURCHASE_INVOICES_COUNT", "PurchaseInvoice"), ("INVOICE_LINES_COUNT", "InvoiceLine"),
                    ("PAYMENTS_COUNT", "Payment"), ("PAYMENT_LINES_COUNT", "PaymentLine") })
                    if (row.ContainsKey(col)) log.Add(new(import.Started, "XML", $"<{tag}>[{Num(col):N0}]"));
                if (import.Completed is { } done)
                    log.Add(new(done, "SAFT_Import", import.Error.Length > 0 ? $"esuat: {import.Error}" : $"finalizat ({import.Status}) in {(done - import.Started).TotalSeconds:0.000} secunde"));
            }

            async Task<Dictionary<string, long>> Counts(string sql)
            {
                var result = new Dictionary<string, long>(StringComparer.Ordinal);
                await using var cmd = new FbCommand(sql, c);
                cmd.Parameters.AddWithValue("@run", run);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct)) result[r.GetString(0).Trim()] = Convert.ToInt64(r.GetValue(1));
                return result;
            }
            var raw = await Counts(@"SELECT 'UOM', COUNT(*) FROM D406_UOM WHERE RUN_ID=@run
UNION ALL SELECT 'PRODUCT', COUNT(*) FROM D406_PRODUCT WHERE RUN_ID=@run
UNION ALL SELECT 'INV_'||SIDE, COUNT(*) FROM D406_INVOICE WHERE RUN_ID=@run GROUP BY SIDE
UNION ALL SELECT 'LINE_'||SIDE, COUNT(*) FROM D406_INVOICE_LINE WHERE RUN_ID=@run GROUP BY SIDE
UNION ALL SELECT 'PAYMENT_LINE', COUNT(*) FROM D406_PAYMENT_LINE WHERE RUN_ID=@run");
            var master = await Counts("SELECT KIND, COUNT(*) FROM D406_MASTER_RECORD WHERE RUN_ID=@run GROUP BY KIND");
            long? R(Dictionary<string, long> d, string k) => d.GetValueOrDefault(k);
            modules.Add(new("MasterFiles", "UOMTable", R(raw, "UOM"), null, 0, "tab=uom"));
            modules.Add(new("MasterFiles", "AnalysisTypeTable", R(master, "AnalysisTypeTableEntry"), null, 0, "tab=accounts&section=MasterFiles%2FAnalysisTypeTable"));
            modules.Add(new("MasterFiles", "MovementTypeTable", R(master, "MovementTypeTableEntry"), null, 0, "tab=accounts&section=MasterFiles%2FMovementTypeTable"));
            modules.Add(new("MasterFiles", "Products", R(raw, "PRODUCT"), null, 0, "tab=products"));
            modules.Add(new("MasterFiles", "PhysicalStock", R(master, "PhysicalStockEntry"), null, 0, "tab=accounts&section=MasterFiles%2FPhysicalStock"));
            modules.Add(new("MasterFiles", "Owners", R(master, "Owner"), null, 0, "tab=accounts&section=MasterFiles%2FOwners"));
            modules.Add(new("MasterFiles", "Assets", R(master, "Asset"), null, 0, "tab=accounts&section=MasterFiles%2FAssets"));
            modules.Add(new("SourceDocuments", "SalesInvoices", R(raw, "INV_Sales"), R(raw, "LINE_Sales"), null, "tab=sales"));
            modules.Add(new("SourceDocuments", "PurchaseInvoices", R(raw, "INV_Purchase"), R(raw, "LINE_Purchase"), null, "tab=purchases"));
            // Desktop shows payment lines in both columns (cntAntet.lblPayments = CateLinii).
            modules.Add(new("SourceDocuments", "Payments", R(raw, "PAYMENT_LINE"), R(raw, "PAYMENT_LINE"), null, "tab=payments"));
            modules.Add(new("SourceDocuments", "MovementOfGoods", null, null, null, null));
            modules.Add(new("SourceDocuments", "AssetTransactions", null, null, null, null));

            await using (var cmd = new FbCommand("SELECT KIND, FILE_NAME, UPLOADED_AT, CONTENT FROM D406_DECLARATION WHERE RUN_ID=@run ORDER BY UPLOADED_AT", c))
            {
                cmd.Parameters.AddWithValue("@run", run);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    var kind = r.GetString(0).Trim();
                    var when = Convert.ToDateTime(r.GetValue(2));
                    try
                    {
                        var doc = DeclarationXml.Load(new MemoryStream((byte[])r.GetValue(3)));
                        var h = DeclarationXml.Header(doc);
                        var n = DeclarationXml.RecordCount(doc, kind);
                        declarations.Add(new(kind, r.IsDBNull(1) ? "" : r.GetString(1), when, h.Cui, h.Luna, h.An, n));
                        log.Add(new(when, "SAFT_Import_Declaratii", $"declaratie preluata : {doc.Root!.Name.LocalName} > {h.Cui}={import?.RegistrationNo}{(kind == "D112A" ? " > luna anterioara" : "")} ({h.Luna}.{h.An}, {n} inregistrari)"));
                    }
                    catch (Exception ex) when (ex is System.Xml.XmlException or InvalidDataException)
                    {
                        log.Add(new(when, "SAFT_Import_Declaratii", $"{kind}: fisier ilizibil ({ex.Message})"));
                    }
                }
            }
        }

        // Each calculated module is isolated so one failure does not hide the rest of the dashboard.
        async Task<T?> Try<T>(string name, Func<Task<T>> f) where T : class
        {
            try { return await f(); }
            catch (Exception ex) { failures[name] = ex.Message; return null; }
        }
        var files = await Try("MasterFiles", () => MasterFilesAsync(runId, ct));
        if (files is not null)
        {
            modules.Insert(0, new("MasterFiles", "GeneralLedgerAccounts", files.Accounts.Count, null, files.Accounts.Count(a => a.Explicatie.Length > 0), "tab=accounts"));
            modules.Insert(1, new("MasterFiles", "Customers", files.Customers.Rows.Count, null, files.Customers.Rows.Count(x => x.Explicatie.Length > 0), "tab=customers"));
            modules.Insert(2, new("MasterFiles", "Suppliers", files.Suppliers.Rows.Count, null, files.Suppliers.Rows.Count(x => x.Explicatie.Length > 0), "tab=suppliers"));
        }
        var tax = await Try("TaxTable", () => TaxTableAsync(runId, ct));
        modules.Insert(files is null ? 0 : 3, new("MasterFiles", "TaxTable", tax?.Detail.Count, null, tax?.Detail.Count(x => x.Explicatie.Length > 0), "tab=tax"));
        var gle = files is null ? null : await Try("GeneralLedgerEntries", () => GeneralLedgerEntriesAsync(runId, files, ct));
        modules.Add(new("GeneralLedgerEntries", "GeneralLedgerEntries", gle?.Transactions.Count, gle?.Transactions.Sum(t => (long)t.Lines.Count),
            gle?.Transactions.Count(t => t.Explicatie.Length > 0), "tab=transactions"));

        var invoices = await Try("D394", () => InvoiceCorrelationAsync(runId, ct));
        var d300 = await Try("D300", () => D300Async(runId, ct));
        modules.Add(new("Correlations", "D394", invoices?.Rows.D394.Count, null, invoices?.Rows.D394.Count(r => r.Explicatie.Length > 0), "tab=accounts&section=Correlations%2FD394"));
        modules.Add(new("Correlations", "D390", invoices?.Rows.D390.Count, null, invoices?.Rows.D390.Count(r => r.Explicatie.Length > 0), "tab=accounts&section=Correlations%2FD390"));
        modules.Add(new("Correlations", "D300", d300?.Rows.Count, null, d300?.Rows.Count(r => r.Explicatie.Length > 0), "tab=accounts&section=Correlations%2FD300"));
        foreach (var kind in new[] { "D207", "D100", "D112" })
        {
            var loaded = declarations.Where(d => d.Kind == kind || (kind == "D112" && d.Kind == "D112A")).ToList();
            modules.Add(new("Correlations", kind, loaded.Count == 0 ? null : loaded.Sum(d => (long)d.Records), null, null, null));
        }
        foreach (var (name, message) in failures) log.Add(new(DateTime.Now, "Calcul", $"{name}: {message}"));
        return new(import!, modules.Select(m => m with { Failure = failures.GetValueOrDefault(FailureKey(m)) }).ToList(), declarations.ToList(),
            log.OrderBy(l => l.At).Reverse().ToList(), gle is null ? null : new(gle.XmlTotals, gle.Calculated));
    }

    private static string FailureKey(DashboardModule m) => m.Name switch
    {
        "GeneralLedgerAccounts" or "Customers" or "Suppliers" => "MasterFiles",
        "D390" => "D394",
        _ => m.Name,
    };

    public async Task<IReadOnlyList<GlaRow>> GeneralLedgerAccountsAsync(Guid runId, CancellationToken ct) => (await MasterFilesAsync(runId, ct)).Accounts;

    /// <summary>GeneralLedgerAccounts, Customers and Suppliers computed together, as the desktop import does.</summary>
    private async Task<MasterFilesResult> MasterFilesUncachedAsync(Guid runId, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var run = runId.ToString();
        async Task Read(string sql, Action<FbDataReader> row)
        {
            await using var cmd = new FbCommand(sql, c);
            cmd.Parameters.AddWithValue("@run", run);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) row(r);
        }
        static string S(FbDataReader r, int i) => r.IsDBNull(i) ? "" : r.GetString(i).Trim();
        static decimal D(FbDataReader r, int i) => r.IsDBNull(i) ? 0m : Convert.ToDecimal(r.GetValue(i));

        var accounts = new List<AccountInput>();
        await Read(@"SELECT ACCOUNT_ID,DESCRIPTION,STANDARD_ACCOUNT_ID,ACCOUNT_TYPE,OPENING_DEBIT,OPENING_CREDIT,CLOSING_DEBIT,CLOSING_CREDIT
FROM D406_ACCOUNT WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL", r => accounts.Add(new(S(r, 0), S(r, 1), S(r, 2), S(r, 3), D(r, 4), D(r, 5), D(r, 6), D(r, 7))));
        var customers = new List<PartyInput>(); var suppliers = new List<PartyInput>();
        await Read(@"SELECT PARTY_KIND,ACCOUNT_ID,PARTY_ID,NAME,REGISTRATION_NO,OPENING_DEBIT,OPENING_CREDIT,CLOSING_DEBIT,CLOSING_CREDIT
FROM D406_PARTY WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL", r =>
            (S(r, 0) == "Customer" ? customers : suppliers).Add(new(S(r, 1), S(r, 2), S(r, 3), S(r, 4), D(r, 5), D(r, 6), D(r, 7), D(r, 8))));
        // DC as in prelucrare.prg 705-720: the CreditAmount update runs last, so it wins when both elements exist.
        var gl = new List<GlPartnerMovement>();
        await Read(@"SELECT ACCOUNT_ID,CUSTOMER_ID,SUPPLIER_ID,
SUM(CASE WHEN COALESCE(CREDIT_AMOUNT,0)<>0 THEN 0 ELSE DEBIT_AMOUNT END), SUM(CASE WHEN COALESCE(CREDIT_AMOUNT,0)<>0 THEN CREDIT_AMOUNT ELSE 0 END)
FROM D406_GL_LINE WHERE RUN_ID=@run GROUP BY ACCOUNT_ID,CUSTOMER_ID,SUPPLIER_ID", r => gl.Add(new(S(r, 0), S(r, 1), S(r, 2), D(r, 3), D(r, 4))));
        // calcule.prg: FCD = lines with indicator C, FCC = indicator D, both Amount + TaxAmount.
        var salesInv = new List<PartnerAmounts>(); var purchInv = new List<PartnerAmounts>();
        await Read(@"SELECT i.SIDE,i.ACCOUNT_ID,i.PARTY_ID,
SUM(CASE WHEN l.DEBIT_CREDIT_IND='C' THEN COALESCE(l.LINE_AMOUNT,0)+COALESCE(l.TAX_AMOUNT,0) ELSE 0 END),
SUM(CASE WHEN l.DEBIT_CREDIT_IND='D' THEN COALESCE(l.LINE_AMOUNT,0)+COALESCE(l.TAX_AMOUNT,0) ELSE 0 END)
FROM D406_INVOICE i LEFT JOIN D406_INVOICE_LINE l ON l.RUN_ID=i.RUN_ID AND l.INVOICE_SOURCE_ORDINAL=i.SOURCE_ORDINAL
WHERE i.RUN_ID=@run GROUP BY i.SIDE,i.ACCOUNT_ID,i.PARTY_ID", r => (S(r, 0) == "Purchase" ? purchInv : salesInv).Add(new(S(r, 1), S(r, 2), D(r, 3), D(r, 4))));
        var custPay = new List<PartnerAmounts>(); var suppPay = new List<PartnerAmounts>(); var payAccounts = new List<string>();
        await Read(@"SELECT ACCOUNT_ID,CUSTOMER_ID,SUPPLIER_ID,SUM(CASE WHEN DEBIT_CREDIT_IND='C' THEN AMOUNT ELSE 0 END),SUM(CASE WHEN DEBIT_CREDIT_IND='D' THEN AMOUNT ELSE 0 END)
FROM D406_PAYMENT_LINE WHERE RUN_ID=@run GROUP BY ACCOUNT_ID,CUSTOMER_ID,SUPPLIER_ID", r =>
        {
            payAccounts.Add(S(r, 0));
            custPay.Add(new(S(r, 0), S(r, 1), D(r, 3), D(r, 4)));
            suppPay.Add(new(S(r, 0), S(r, 2), D(r, 3), D(r, 4)));
        });

        var referenced = gl.Select(x => x.AccountId).Concat(salesInv.Concat(purchInv).Select(x => x.AccountId)).Concat(payAccounts).ToList();
        var glaIds = accounts.Select(a => a.AccountId).Concat(referenced).Where(x => x.Length > 0).ToHashSet(StringComparer.Ordinal);
        var info = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        foreach (var a in accounts) info.TryAdd(a.AccountId, (a.Description ?? "", a.StandardAccountId ?? ""));
        // GeneralLedgerAccounts.FC: set from Customers, then Suppliers (last update wins).
        var supplierAccounts = suppliers.Select(x => x.AccountId).ToHashSet(StringComparer.Ordinal);
        var customerAccounts = customers.Select(x => x.AccountId).Where(x => !supplierAccounts.Contains(x)).ToHashSet(StringComparer.Ordinal);

        var cust = PartnerCalculation.Compute(true, customers, customerAccounts, supplierAccounts, gl, salesInv, custPay, glaIds, info);
        var supp = PartnerCalculation.Compute(false, suppliers, supplierAccounts, customerAccounts, gl, purchInv, suppPay, glaIds, info);
        var flags = new PartnerAccountFlags(cust.AccountsWithMissingPartner.ToHashSet(StringComparer.Ordinal), supp.AccountsWithMissingPartner.ToHashSet(StringComparer.Ordinal),
            cust.Rows.Where(r => r.ExplicatieForAccount.Length > 0).Select(r => r.AccountId).ToHashSet(StringComparer.Ordinal),
            supp.Rows.Where(r => r.ExplicatieForAccount.Length > 0).Select(r => r.AccountId).ToHashSet(StringComparer.Ordinal));

        var moves = new Dictionary<string, AccountMovements>(StringComparer.Ordinal);
        AccountMovements M(string id) => moves.TryGetValue(id, out var m) ? m : new(0, 0, 0, 0, 0, 0);
        foreach (var g in gl) { var m = M(g.AccountId); moves[g.AccountId] = m with { Rcd = m.Rcd + g.Rcd, Rcc = m.Rcc + g.Rcc }; }
        foreach (var g in salesInv.Concat(purchInv)) { var m = M(g.AccountId); moves[g.AccountId] = m with { Fcd = m.Fcd + g.Debit, Fcc = m.Fcc + g.Credit }; }
        foreach (var g in custPay) { var m = M(g.AccountId); moves[g.AccountId] = m with { Pcd = m.Pcd + g.Debit, Pcc = m.Pcc + g.Credit }; }
        var gla = GeneralLedgerAccountsCalculation.Compute(accounts, moves, referenced, partners: flags);
        return new(gla, cust, supp);
    }

    private static async Task<(string? FileName, System.Xml.Linq.XDocument? Xml)> DeclarationAsync(FbConnection c, Guid runId, string kind, CancellationToken ct)
    {
        await using var cmd = new FbCommand("SELECT FILE_NAME, CONTENT FROM D406_DECLARATION WHERE RUN_ID=@run AND KIND=@kind", c);
        cmd.Parameters.AddWithValue("@run", runId.ToString());
        cmd.Parameters.AddWithValue("@kind", kind);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return (null, null);
        return (r.IsDBNull(0) ? null : r.GetString(0), DeclarationXml.Load(new MemoryStream((byte[])r.GetValue(1))));
    }

    private async Task<D300Result> D300UncachedAsync(Guid runId, CancellationToken ct)
    {
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var header = await HeaderAsync(c, runId, ct);
        string? fileName = null; D300Declaration? declaration = null;
        await using (var cmd = new FbCommand("SELECT FILE_NAME, CONTENT FROM D406_DECLARATION WHERE RUN_ID=@run AND KIND='D300'", c))
        {
            cmd.Parameters.AddWithValue("@run", runId.ToString());
            await using var r = await cmd.ExecuteReaderAsync(ct);
            if (await r.ReadAsync(ct))
            {
                fileName = r.IsDBNull(0) ? null : r.GetString(0);
                declaration = D300Declaration.Parse(new MemoryStream((byte[])r.GetValue(1)));
            }
        }
        var tax = new List<SAFTValidator.Application.Declarations.GlTaxRow>();
        await using (var cmd = new FbCommand(@"SELECT t.TAX_CODE,t.TAX_PERCENTAGE,l.ACCOUNT_ID,l.DEBIT_AMOUNT,l.CREDIT_AMOUNT," + EffectiveTaxBase + @",t.TAX_AMOUNT
FROM D406_GL_TAX_INFORMATION t JOIN D406_GL_LINE l ON l.RUN_ID=t.RUN_ID AND l.SOURCE_ORDINAL=t.GL_LINE_SOURCE_ORDINAL
WHERE t.RUN_ID=@run", c))
        {
            cmd.Parameters.AddWithValue("@run", runId.ToString());
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                decimal? D(int i) => r.IsDBNull(i) ? null : Convert.ToDecimal(r.GetValue(i));
                var debit = D(3) ?? 0m; var credit = D(4) ?? 0m;
                // Same D/C resolution as the GLE grid (saft_import_prelucrare.prg 705-720).
                var (dc, amount) = debit != 0 && credit == 0 ? ("D", debit) : credit != 0 && debit == 0 ? ("C", credit) : ("", 0m);
                tax.Add(new(r.IsDBNull(0) ? null : r.GetString(0), D(1), r.IsDBNull(2) ? null : r.GetString(2), dc, amount, D(5), D(6)));
            }
        }
        var accounts = new List<GlAccountBalance>();
        await using (var cmd = new FbCommand("SELECT STANDARD_ACCOUNT_ID,OPENING_DEBIT,OPENING_CREDIT,CLOSING_DEBIT,CLOSING_CREDIT,ACCOUNT_TYPE FROM D406_ACCOUNT WHERE RUN_ID=@run ORDER BY SOURCE_ORDINAL", c))
        {
            cmd.Parameters.AddWithValue("@run", runId.ToString());
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                accounts.Add(new(r.IsDBNull(0) ? null : r.GetString(0), Convert.ToDecimal(r.GetValue(1)), Convert.ToDecimal(r.GetValue(2)), Convert.ToDecimal(r.GetValue(3)), Convert.ToDecimal(r.GetValue(4)), r.IsDBNull(5) ? "" : r.GetString(5)));
        }
        return new(fileName, declaration, D300Correlation.Compute(declaration, header.Start, tax, accounts, VatReference.Desktop));
    }

    // Desktop default (llTaxBase = .F., saft_import_prelucrare.prg 60-89, 752): an empty TaxBase on the only TaxInformation of a GL line
    // takes the line amount (credit overrides debit), unless the tax amount is empty too.
    private const string EffectiveTaxBase = @"CASE WHEN COALESCE(t.TAX_BASE,0)<>0 THEN t.TAX_BASE
WHEN COALESCE(t.TAX_AMOUNT,0)<>0 AND (SELECT COUNT(*) FROM D406_GL_TAX_INFORMATION t2 WHERE t2.RUN_ID=t.RUN_ID AND t2.GL_LINE_SOURCE_ORDINAL=t.GL_LINE_SOURCE_ORDINAL)=1
THEN COALESCE(NULLIF(l.CREDIT_AMOUNT,0),l.DEBIT_AMOUNT,0) ELSE COALESCE(t.TAX_BASE,0) END";

    private static volatile bool _schemaReady;

    /// <summary>Applies database/023_d406_declaration.sql when the table is missing, so existing databases keep working.</summary>
    private static async Task EnsureSchemaAsync(FbConnection c, CancellationToken ct)
    {
        if (_schemaReady) return;
        await using (var check = new FbCommand("SELECT COUNT(*) FROM RDB$RELATIONS WHERE RDB$RELATION_NAME='D406_DECLARATION'", c))
        {
            if (Convert.ToInt32(await check.ExecuteScalarAsync(ct)) == 0)
            {
                await using var create = new FbCommand(@"CREATE TABLE D406_DECLARATION (
    ID CHAR(36) NOT NULL PRIMARY KEY, RUN_ID CHAR(36) NOT NULL, KIND VARCHAR(8) NOT NULL, FILE_NAME VARCHAR(260),
    UPLOADED_AT TIMESTAMP NOT NULL, CONTENT BLOB SUB_TYPE BINARY NOT NULL, CONSTRAINT UQ_D406_DECLARATION UNIQUE (RUN_ID, KIND))", c);
                try { await create.ExecuteNonQueryAsync(ct); }
                catch (FbException ex) when (ex.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase)) { }
            }
        }
        _schemaReady = true;
    }

    // D406 RegistrationNumber carries the "00" type prefix (009602646) and may have "RO"; declarations use the bare CUI (9602646).
    // The desktop compares against the header TaxRegistrationNumber, which is the bare CUI as well.
    internal static string Cui(string value) => new string(value.Where(char.IsAsciiDigit).ToArray()).TrimStart('0');

    private static async Task<(string Cui, DateOnly Start, DateOnly End)> HeaderAsync(FbConnection c, Guid runId, CancellationToken ct)
    {
        await EnsureSchemaAsync(c, ct);
        await using var cmd = new FbCommand("SELECT REGISTRATION_NO,PERIOD_START,PERIOD_START_YEAR,PERIOD_END,PERIOD_END_YEAR FROM D406_HEADER WHERE RUN_ID=@run", c);
        cmd.Parameters.AddWithValue("@run", runId.ToString());
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct) || r.IsDBNull(1) || r.IsDBNull(2)) throw new InvalidOperationException("Antetul D406 lipseste pentru acest RunId.");
        int I(int i) => Convert.ToInt32(r.GetValue(i));
        var start = new DateOnly(I(2), I(1), 1);
        var end = r.IsDBNull(3) || r.IsDBNull(4) ? start : new DateOnly(I(4), I(3), 1);
        return (r.IsDBNull(0) ? "" : r.GetString(0), start, end.AddMonths(1).AddDays(-1));
    }
}
