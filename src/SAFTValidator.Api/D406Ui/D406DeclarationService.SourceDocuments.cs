using System.Globalization;
using FirebirdSql.Data.FirebirdClient;
using SAFTValidator.Application.Declarations;
namespace SAFTValidator.Api.D406Ui;

public sealed record SourceTotals(decimal NumberOfEntries, decimal TotalDebit, decimal TotalCredit);
public sealed record SourceInvoiceLine(string AccountId, string ProductCode, string Description, string InvoiceUom, decimal Quantity, decimal UnitPrice,
    decimal Amount, string TaxCode, string TaxType, decimal TaxPercentage, decimal TaxAmount, string Dc, string GoodsServicesId, string ProductDescription,
    decimal ExchangeRate, string StandardAccountId, string Explicatie);
public sealed record SourceInvoice(string InvoiceNo, DateOnly? InvoiceDate, string InvoiceType, string AccountId, string StandardId, string Partener,
    string Country, string City, string Region, string StreetName, string Number, decimal NetTotal, decimal GrossTotal, string CustomerId, string SupplierId,
    string Explicatie, string SelfBilling, IReadOnlyList<SourceInvoiceLine> Lines);
public sealed record SourceInvoices(SourceTotals? Xml, SourceTotals Calculated, IReadOnlyList<SourceInvoice> Invoices);
public sealed record SourcePayment(string AccountId, string PaymentRefNo, DateOnly? TransactionDate, string Description, string PaymentMethod, string Name,
    string Analitic, string Dc, decimal Amount, string CustomerId, string SupplierId, string Explicatie, decimal CurrencyAmount, string TaxType, string TaxCode,
    decimal TaxPercentage, string TaxPointDate, decimal TaxAmount, decimal TaxBase, string CurrencyCode, decimal ExchangeRate, long Id);
public sealed record SourcePayments(SourceTotals? Xml, SourceTotals Calculated, IReadOnlyList<SourcePayment> Payments);

/// <summary>
/// Desktop SourceDocuments pages (saft_import_prelucrare.prg SalesInvoices / PurchaseInvoices / Payments / WhereIsProducts,
/// saft_import_calcule.prg *Totals2).
/// </summary>
public sealed partial class D406DeclarationService
{
    public Task<SourceInvoices> SalesInvoicesAsync(Guid runId, CancellationToken ct) =>
        Cached(runId, "sales", () => InvoicesUncachedAsync(runId, purchase: false));
    public Task<SourceInvoices> PurchaseInvoicesAsync(Guid runId, CancellationToken ct) =>
        Cached(runId, "purchases", () => InvoicesUncachedAsync(runId, purchase: true));
    public Task<SourcePayments> PaymentsAsync(Guid runId, CancellationToken ct) =>
        Cached(runId, "payments", () => PaymentsUncachedAsync(runId));

    private static string S(FbDataReader r, int i) => r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture)!.Trim();
    private static decimal M(FbDataReader r, int i) => r.IsDBNull(i) ? 0m : Convert.ToDecimal(r.GetValue(i));
    private static DateOnly? Dt(FbDataReader r, int i) => r.IsDBNull(i) ? null : DateOnly.FromDateTime(Convert.ToDateTime(r.GetValue(i))) is var d && d.Year > 1 ? d : null;
    private static decimal Num(string? v) => decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0m;

    private static async Task<Dictionary<long, IReadOnlyDictionary<string, string>>> ExtrasAsync(FbConnection c, Guid runId, string kind, CancellationToken ct)
    {
        var map = new Dictionary<long, IReadOnlyDictionary<string, string>>();
        foreach (var row in await MasterRecordsAsync(c, runId, kind, ct))
            if (long.TryParse(row.GetValueOrDefault("Owner"), out var owner)) map[owner] = row;
        return map;
    }

    private static async Task<SourceTotals?> XmlTotalsAsync(FbConnection c, Guid runId, string kind, CancellationToken ct)
    {
        var rows = await MasterRecordsAsync(c, runId, kind, ct);
        if (rows.Count == 0) return null;
        decimal V(string k) => Num(rows.Select(t => t.GetValueOrDefault(k)).FirstOrDefault(v => v is not null));
        return new(V("NumberOfEntries"), V("TotalDebit"), V("TotalCredit"));
    }

    private async Task<SourceInvoices> InvoicesUncachedAsync(Guid runId, bool purchase)
    {
        var ct = CancellationToken.None;
        var master = await MasterFilesAsync(runId, ct);
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var run = runId.ToString();
        var side = purchase ? "Purchase" : "Sales";
        var partners = purchase ? master.Suppliers : master.Customers;
        var accounts = master.Accounts.Where(a => !a.LipsaCont).Select(a => a.AccountId).ToHashSet(StringComparer.Ordinal);
        var known = partners.Rows.Where(r => !r.Missing).ToList();
        var byAccount = known.GroupBy(r => (r.AccountId, r.PartyId)).ToDictionary(g => g.Key, g => g.First());
        var byParty = known.GroupBy(r => r.PartyId).ToDictionary(g => g.Key, g => g.First());
        var missing = partners.Rows.Where(r => r.Missing).Select(r => (r.AccountId, r.PartyId)).ToHashSet();
        var products = new HashSet<string>(StringComparer.Ordinal);
        await using (var cmd = new FbCommand("SELECT PRODUCT_CODE FROM D406_PRODUCT WHERE RUN_ID=@run", c))
        {
            cmd.Parameters.AddWithValue("@run", run);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) products.Add(S(r, 0));
        }
        var codes = VatReference.Desktop.SaftTva.GroupBy(x => x.TaxCode.Trim()).ToDictionary(g => g.Key, g => g.Last());
        var invoiceExtra = await ExtrasAsync(c, runId, "InvoiceExtra", ct);
        var lineExtra = await ExtrasAsync(c, runId, "InvoiceLineExtra", ct);

        var lines = new Dictionary<long, List<SourceInvoiceLine>>();
        await using (var cmd = new FbCommand(@"SELECT INVOICE_SOURCE_ORDINAL,SOURCE_ORDINAL,ACCOUNT_ID,PRODUCT_CODE,DESCRIPTION,QUANTITY,UNIT_PRICE,LINE_AMOUNT,TAX_CODE,TAX_TYPE,
TAX_PERCENTAGE,TAX_AMOUNT,DEBIT_CREDIT_IND FROM D406_INVOICE_LINE WHERE RUN_ID=@run AND SIDE=@side ORDER BY SOURCE_ORDINAL", c))
        {
            cmd.Parameters.AddWithValue("@run", run); cmd.Parameters.AddWithValue("@side", side);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var e = lineExtra.GetValueOrDefault(Convert.ToInt64(r.GetValue(1))) ?? new Dictionary<string, string>();
                var account = S(r, 2); var product = S(r, 3); var taxCode = S(r, 8);
                var pct = codes.TryGetValue(taxCode, out var code) ? code.PTva : M(r, 10);
                var expl = "";
                if (!accounts.Contains(account)) expl += "#Cont2";
                // WhereIsProducts: sales on 707/701, purchases on class 3, without the product in MasterFiles.
                var productAccount = purchase ? account.StartsWith('3') : account.StartsWith("707", StringComparison.Ordinal) || account.StartsWith("701", StringComparison.Ordinal);
                if (productAccount && !products.Contains(product)) expl += "#Products";
                (lines.TryGetValue(Convert.ToInt64(r.GetValue(0)), out var list) ? list : lines[Convert.ToInt64(r.GetValue(0))] = []).Add(new(
                    account, product, S(r, 4), e.GetValueOrDefault("InvoiceUOM", ""), M(r, 5), M(r, 6), M(r, 7), taxCode, S(r, 9), pct, M(r, 11), S(r, 12),
                    e.GetValueOrDefault("GoodsServicesID", ""), e.GetValueOrDefault("ProductDescription", ""), Num(e.GetValueOrDefault("ExchangeRate")), "", expl));
            }
        }

        var invoices = new List<SourceInvoice>();
        await using (var cmd = new FbCommand(@"SELECT SOURCE_ORDINAL,INVOICE_NO,INVOICE_DATE,INVOICE_TYPE,ACCOUNT_ID,PARTY_ID,SELF_BILLING
FROM D406_INVOICE WHERE RUN_ID=@run AND SIDE=@side ORDER BY SOURCE_ORDINAL", c))
        {
            cmd.Parameters.AddWithValue("@run", run); cmd.Parameters.AddWithValue("@side", side);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var ordinal = Convert.ToInt64(r.GetValue(0));
                var e = invoiceExtra.GetValueOrDefault(ordinal) ?? new Dictionary<string, string>();
                var account = S(r, 4); var party = S(r, 5);
                var own = lines.GetValueOrDefault(ordinal) ?? [];
                var partner = byAccount.GetValueOrDefault((account, party));
                var expl = "";
                if (own.Any(l => l.Explicatie.Contains("#Cont2"))) expl += "#Cont2";
                if (missing.Contains((account, party))) expl += purchase ? "#Supplier" : "#Customer";
                if (!accounts.Contains(account)) expl += "#Cont";
                // The explanation of one line (the first that has one) is appended; the desktop does it for purchases too (CRIDA 09.2026: 34 = invoices with a class 3 line).
                if (own.FirstOrDefault(l => l.Explicatie.Length > 0) is { } bad) expl += bad.Explicatie;
                var net = own.Sum(l => l.Amount);
                // StandardID stays empty in the desktop grids.
                invoices.Add(new(S(r, 1), Dt(r, 2), S(r, 3), account, "",
                    partner?.Denumire ?? byParty.GetValueOrDefault(party)?.Denumire ?? "",
                    e.GetValueOrDefault("Country", ""), e.GetValueOrDefault("City", ""), e.GetValueOrDefault("Region", ""),
                    e.GetValueOrDefault("StreetName", ""), e.GetValueOrDefault("Number", ""), net, net + own.Sum(l => l.TaxAmount),
                    purchase ? "" : party, purchase ? party : "", expl, M(r, 6) == 0 ? "0" : "1", own));
            }
        }

        // *Totals2: purchases leave out the VAT of 300901-300905.
        static bool NoVat(string code) => code is "300901" or "300902" or "300903" or "300904" or "300905";
        var all = invoices.SelectMany(i => i.Lines).ToList();
        decimal Side(string dc) => all.Where(l => l.Dc == dc).Sum(l => l.Amount + (purchase && NoVat(l.TaxCode) ? 0 : l.TaxAmount));
        var calculated = new SourceTotals(invoices.Count, Side("D"), Side("C"));
        return new(await XmlTotalsAsync(c, runId, purchase ? "PurchaseInvoicesTotals" : "SalesInvoicesTotals", ct), calculated, invoices);
    }

    private async Task<SourcePayments> PaymentsUncachedAsync(Guid runId)
    {
        var ct = CancellationToken.None;
        var master = await MasterFilesAsync(runId, ct);
        await using var c = new FbConnection(ConnectionString); await c.OpenAsync(ct);
        var header = await HeaderAsync(c, runId, ct);
        var firm = header.Cui.Trim();
        var accounts = master.Accounts.Where(a => !a.LipsaCont).Select(a => a.AccountId).ToHashSet(StringComparer.Ordinal);
        var customers = master.Customers.Rows.Where(r => !r.Missing).ToList();
        var suppliers = master.Suppliers.Rows.Where(r => !r.Missing).ToList();
        var customerKeys = customers.Select(r => (r.AccountId, r.PartyId)).ToHashSet();
        var supplierKeys = suppliers.Select(r => (r.AccountId, r.PartyId)).ToHashSet();
        var customerProblems = master.Customers.Rows.Where(r => r.Missing).Select(r => (r.AccountId, r.PartyId)).ToHashSet();
        var supplierProblems = master.Suppliers.Rows.Where(r => r.Missing).Select(r => (r.AccountId, r.PartyId)).ToHashSet();
        var customerNames = customers.GroupBy(r => r.PartyId).ToDictionary(g => g.Key, g => g.First().Denumire);
        var supplierNames = suppliers.GroupBy(r => r.PartyId).ToDictionary(g => g.Key, g => g.First().Denumire);
        var whtTypes = VatReference.SaftWht.Select(w => w.TaxType.Trim()).Where(t => t.Length > 0).ToHashSet();
        var extra = await ExtrasAsync(c, runId, "PaymentLineExtra", ct);

        var payments = new List<SourcePayment>();
        await using (var cmd = new FbCommand(@"SELECT l.SOURCE_ORDINAL,l.ACCOUNT_ID,l.PAYMENT_REF_NO,p.TRANSACTION_DATE,p.DESCRIPTION,p.PAYMENT_METHOD,l.DEBIT_CREDIT_IND,l.AMOUNT,
l.CUSTOMER_ID,l.SUPPLIER_ID,l.TAX_TYPE,l.TAX_CODE,l.TAX_AMOUNT,l.PAYMENT_SOURCE_ORDINAL
FROM D406_PAYMENT_LINE l JOIN D406_PAYMENT p ON p.RUN_ID=l.RUN_ID AND p.SOURCE_ORDINAL=l.PAYMENT_SOURCE_ORDINAL WHERE l.RUN_ID=@run ORDER BY l.SOURCE_ORDINAL", c))
        {
            cmd.Parameters.AddWithValue("@run", runId.ToString());
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var id = Convert.ToInt64(r.GetValue(0));
                var e = extra.GetValueOrDefault(id) ?? new Dictionary<string, string>();
                var account = S(r, 1); var customer = S(r, 8); var supplier = S(r, 9); var taxType = S(r, 10); var taxAmount = M(r, 12);
                // Analitic / Denumire as in Payments (prelucrare.prg 202-204, 632-638): supplier, then customer, then the company itself.
                var analitic = customer == "0" ? supplier : supplier == "0" ? customer : customer == supplier && customer == firm ? supplier : "";
                var name = "";
                if (supplierNames.TryGetValue(supplier, out var sn)) { name = sn; analitic = supplier; }
                if (customerNames.TryGetValue(customer, out var cn)) { name = cn; analitic = customer; }
                if ((customer == firm || supplier == firm) && firm.Length > 0) analitic = firm; // the header keeps no company name; the partner name of the firm id stays
                var expl = "";
                if (!accounts.Contains(account)) expl += "#Cont";
                if (string.CompareOrdinal(account, "8") >= 0) expl += "#Clasa8";
                if (customerProblems.Contains((account, customer)) || (!(customer == "0" || customer == firm) && !customerKeys.Contains((account, customer)))) expl += "#Customer";
                if (supplierProblems.Contains((account, supplier)) || (!(supplier == "0" || supplier == firm) && !supplierKeys.Contains((account, supplier)))) expl += "#Supplier";
                if (taxAmount != 0 && !whtTypes.Contains(taxType)) expl += "#TTT+";
                if (taxAmount == 0 && whtTypes.Contains(taxType)) expl += "#TTT-";
                payments.Add(new(account, S(r, 2), Dt(r, 3), S(r, 4), S(r, 5), name, analitic, S(r, 6), M(r, 7), customer, supplier, expl,
                    Num(e.GetValueOrDefault("CurrencyAmount")), taxType, S(r, 11), Num(e.GetValueOrDefault("TaxPercentage")), e.GetValueOrDefault("TaxPointDate", ""),
                    taxAmount, Num(e.GetValueOrDefault("TaxBase")), e.GetValueOrDefault("CurrencyCode", ""), Num(e.GetValueOrDefault("ExchangeRate")), id));
            }
        }
        var refs = new HashSet<long>();
        await using (var cmd = new FbCommand("SELECT DISTINCT PAYMENT_SOURCE_ORDINAL FROM D406_PAYMENT_LINE WHERE RUN_ID=@run", c))
        {
            cmd.Parameters.AddWithValue("@run", runId.ToString());
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) refs.Add(Convert.ToInt64(r.GetValue(0)));
        }
        var calculated = new SourceTotals(refs.Count, payments.Where(p => p.Dc == "D").Sum(p => p.Amount), payments.Where(p => p.Dc == "C").Sum(p => p.Amount));
        return new(await XmlTotalsAsync(c, runId, "PaymentsTotals", ct), calculated, payments);
    }
}
