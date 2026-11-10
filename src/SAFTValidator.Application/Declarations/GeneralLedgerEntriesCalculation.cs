namespace SAFTValidator.Application.Declarations;

public sealed record GleTransactionInput(long Ordinal, string TransactionId, string JournalId, int Period, int PeriodYear,
    DateOnly? TransactionDate, DateOnly? SystemEntryDate, DateOnly? GlPostingDate, string CustomerId, string SupplierId);
public sealed record GleLineInput(long Ordinal, long TransactionOrdinal, string TransactionId, string RecordId, string AccountId,
    string CustomerId, string SupplierId, string Description, decimal DebitAmount, decimal CreditAmount, string CurrencyCode,
    decimal CurrencyAmount, decimal ExchangeRate);
public sealed record GleTaxInput(long LineOrdinal, string TaxType, string TaxCode, decimal? TaxPercentage, decimal TaxBase, decimal TaxAmount);
public sealed record GleXmlTotals(decimal NumberOfEntries, decimal TotalDebit, decimal TotalCredit);

/// <summary>Partner data the desktop uses while building GeneralLedgerEntries (Customers/Suppliers after Journal).</summary>
public sealed record GlePartners(
    IReadOnlyDictionary<string, string> CustomerNames, IReadOnlyDictionary<string, string> SupplierNames,
    IReadOnlySet<(string Account, string Party)> MissingCustomers, IReadOnlySet<(string Account, string Party)> MissingSuppliers,
    IReadOnlySet<(string Account, string Party)> DuplicateCustomers, IReadOnlySet<(string Account, string Party)> DuplicateSuppliers);

public sealed class GleTransaction
{
    public long Nid { get; init; }
    public string TransactionId { get; init; } = "";
    public string JournalId { get; init; } = "";
    public string Period { get; init; } = "";
    public DateOnly? TransactionDate { get; init; }
    public DateOnly? SystemEntryDate { get; init; }
    public DateOnly? GlPostingDate { get; init; }
    public string CustomerId { get; init; } = "";
    public string SupplierId { get; init; } = "";
    public string Denumire { get; set; } = "";
    public string Explicatie { get; set; } = "";
    public bool ProblemaBaza { get; set; }
    public bool ProblemaTva { get; set; }
    public List<GleLine> Lines { get; } = [];
}

public sealed class GleLine
{
    public long Ordinal { get; init; }
    public string RecordId { get; init; } = "";
    public string TransactionId { get; init; } = "";
    public string AccountId { get; init; } = "";
    public string CustomerId { get; init; } = "";
    public string SupplierId { get; init; } = "";
    public string Description { get; init; } = "";
    public string Dc { get; init; } = "";
    public decimal Amount { get; init; }
    public string CurrencyCode { get; init; } = "";
    public decimal CurrencyAmount { get; init; }
    public decimal ExchangeRate { get; init; }
    public decimal TaxBase { get; set; }
    public decimal TaxAmount { get; set; }
    public string StandardId { get; init; } = "";
    public string Explicatie { get; set; } = "";
    public bool ProblemaBaza { get; set; }
    public bool ProblemaTva { get; set; }
    public List<GleTax> Taxes { get; } = [];
}

public sealed class GleTax
{
    public string AccountId { get; init; } = "";
    public string Description { get; set; } = "";
    public string Dc { get; init; } = "";
    public decimal Amount { get; set; }
    public string TaxType { get; init; } = "";
    public string TaxCode { get; init; } = "";
    public decimal TaxPercentage { get; set; }
    public decimal TaxBase { get; set; }
    public decimal TaxAmount { get; init; }
    public decimal TaxBase2 { get; set; }
    public decimal TaxAmount2 { get; set; }
    public decimal TaxBaseD { get; set; }
    public decimal TaxAmountD { get; set; }
    public string Explicatie { get; set; } = "";
}

public sealed record GleResult(IReadOnlyList<GleTransaction> Transactions, GleXmlTotals? XmlTotals, GleXmlTotals Calculated);

/// <summary>
/// Port of desktop saft_import_prelucrare.prg: TaxInformation (35-95), PROCEDURE Journal, SAFT_Import_Moneda_Post
/// (called twice, so currency flags appear twice) and the GeneralLedgerEntries(Lines) flags (176-195, #Dubluri).
/// Settings llTaxBase and llProblemeTVA are off, as in the desktop defaults.
/// </summary>
public static class GeneralLedgerEntriesCalculation
{
    public static GleResult Compute(IReadOnlyList<GleTransactionInput> transactions, IReadOnlyList<GleLineInput> lines,
        IReadOnlyList<GleTaxInput> taxes, GleXmlTotals? xmlTotals, string defaultCurrency, IReadOnlySet<string> xmlAccounts,
        GlePartners partners, VatReference reference)
    {
        var saftTva = reference.SaftTva.GroupBy(c => c.TaxCode.Trim()).ToDictionary(g => g.Key, g => g.Last());
        var wht = VatReference.SaftWht.GroupBy(c => c.TaxCode.Trim()).ToDictionary(g => g.Key, g => g.Last());
        var tt = VatReference.SaftTt.GroupBy(c => c.TaxType.Trim()).ToDictionary(g => g.Key, g => g.Last());
        var taxByLine = taxes.GroupBy(t => t.LineOrdinal).ToDictionary(g => g.Key, g => g.ToList());

        var gle = transactions.OrderBy(t => t.Ordinal).Select(t => new GleTransaction
        {
            Nid = t.Ordinal, TransactionId = t.TransactionId.Trim(), JournalId = t.JournalId.Trim(), Period = $"{t.Period} - {t.PeriodYear}",
            TransactionDate = t.TransactionDate, SystemEntryDate = t.SystemEntryDate, GlPostingDate = t.GlPostingDate,
            CustomerId = t.CustomerId.Trim(), SupplierId = t.SupplierId.Trim(),
            // Suppliers first, then Customers (the later UPDATE wins).
            Denumire = partners.CustomerNames.TryGetValue(t.CustomerId.Trim(), out var c) ? c
                : partners.SupplierNames.TryGetValue(t.SupplierId.Trim(), out var s) ? s : "",
        }).ToList();
        var byOrdinal = gle.ToDictionary(t => t.Nid);

        decimal totalDebit = 0, totalCredit = 0;
        foreach (var l in lines.OrderBy(l => l.Ordinal))
        {
            // DebitAmount is applied first and CreditAmount second, so credit wins when both exist.
            var (dc, amount) = l.CreditAmount != 0 ? ("C", l.CreditAmount) : l.DebitAmount != 0 ? ("D", l.DebitAmount) : ("", 0m);
            if (dc == "D") totalDebit += amount; else if (dc == "C") totalCredit += amount;
            var line = new GleLine
            {
                Ordinal = l.Ordinal, RecordId = l.RecordId.Trim(), TransactionId = l.TransactionId.Trim(), AccountId = l.AccountId.Trim(),
                CustomerId = l.CustomerId.Trim(), SupplierId = l.SupplierId.Trim(), Description = l.Description.Trim(), Dc = dc, Amount = amount,
                CurrencyCode = l.CurrencyCode.Trim(), CurrencyAmount = l.CurrencyAmount, ExchangeRate = l.ExchangeRate,
            };
            var infos = taxByLine.TryGetValue(l.Ordinal, out var list) ? list : [];
            var unic = infos.Count == 1;
            foreach (var i in infos)
            {
                saftTva.TryGetValue(i.TaxCode.Trim(), out var code);
                var pct = i.TaxPercentage is null or 0 ? code?.PTva ?? 0m : i.TaxPercentage.Value;
                var taxBase2 = i.TaxBase == 0 && unic ? amount : 0m;
                if (taxBase2 == 0) taxBase2 = i.TaxBase;
                var taxAmount2 = Round(taxBase2 * (pct / 100m), 2);
                if (i.TaxBase == 0 && i.TaxAmount == 0) { taxBase2 = 0; taxAmount2 = 0; }
                var baseD = i.TaxBase - taxBase2;
                var amountD = i.TaxAmount - taxAmount2;
                var tax = new GleTax
                {
                    AccountId = line.AccountId, Dc = dc, Amount = amount, TaxType = i.TaxType.Trim(), TaxCode = i.TaxCode.Trim(),
                    TaxPercentage = pct, TaxAmount = i.TaxAmount, TaxBase2 = taxBase2, TaxAmount2 = taxAmount2,
                    TaxBaseD = Math.Abs(baseD) < 0.5m ? 0 : baseD, TaxAmountD = Math.Abs(amountD) < 0.5m ? 0 : amountD,
                    // !llTaxBase: an empty TaxBase is replaced by TaxBase2 after the differences are computed.
                    TaxBase = i.TaxBase == 0 && taxBase2 != 0 ? taxBase2 : i.TaxBase,
                };
                // PROCEDURE D300 (Vicos 06.07.2023) negates Amount and TaxBase of 609/767 discounts with negative VAT.
                if (code is not null && code.TTva.Trim().Length > 0 && !code.TIncasare && !tax.AccountId.StartsWith("4428", StringComparison.Ordinal)
                    && (tax.AccountId.StartsWith("609", StringComparison.Ordinal) || tax.AccountId.StartsWith("767", StringComparison.Ordinal)) && tax.TaxAmount < 0)
                {
                    tax.Amount = -tax.Amount; tax.TaxBase = -tax.TaxBase;
                }
                if (code is not null) tax.Description = code.Denumire;
                if (wht.TryGetValue(tax.TaxCode, out var w)) tax.Description = w.Denumire;
                if (tax.Description.Length == 0 && tt.TryGetValue(tax.TaxType, out var t)) tax.Description = t.Denumire;
                // Tax rows never receive CurrencyCode/CurrencyAmount/ExchangeRate on the desktop.
                tax.Explicatie = CurrencyFlags("", 0, tax.Amount, 0, defaultCurrency) + CurrencyFlags("", 0, tax.Amount, 0, defaultCurrency);
                line.Taxes.Add(tax);
            }
            line.TaxAmount = infos.Count == 0 ? 0 : infos[^1].TaxAmount;
            line.TaxBase = line.TaxAmount != 0 ? amount : 0;
            line.ProblemaBaza = line.TaxBase != 0 && Math.Abs(Math.Abs(amount) - Math.Abs(line.TaxBase)) > 1;
            line.ProblemaTva = line.Taxes.Sum(t => t.TaxAmountD) != 0;
            if (byOrdinal.TryGetValue(l.TransactionOrdinal, out var owner)) owner.Lines.Add(line);
        }

        // SAFT_Import_Moneda_Post runs twice; each run appends the line flags and copies the line Explicatie to its transaction.
        for (var pass = 0; pass < 2; pass++)
            foreach (var t in gle)
                foreach (var line in t.Lines)
                {
                    line.Explicatie += CurrencyFlags(line.CurrencyCode, line.ExchangeRate, line.Amount, line.CurrencyAmount, defaultCurrency);
                    if (line.Explicatie.Length > 0) t.Explicatie += line.Explicatie;
                }

        foreach (var t in gle)
        {
            bool cont = false, clasa8 = false, customer = false, supplier = false, baza = false, tva = false, bt = false;
            foreach (var line in t.Lines)
            {
                var lipsaCont = !xmlAccounts.Contains(line.AccountId);
                var isClasa8 = string.CompareOrdinal(line.AccountId, "8") >= 0;
                var lipsaCustomer = partners.MissingCustomers.Contains((line.AccountId, line.CustomerId));
                var lipsaSupplier = partners.MissingSuppliers.Contains((line.AccountId, line.SupplierId));
                var problemaBt = line.Amount == line.TaxAmount && line.Amount != 0;
                if (lipsaCont) line.Explicatie += "#Cont";
                if (isClasa8) line.Explicatie += "#Clasa8";
                if (lipsaCustomer) line.Explicatie += "#Customer";
                if (lipsaSupplier) line.Explicatie += "#Supplier";
                if (line.ProblemaBaza) line.Explicatie += "#Baza";
                if (line.ProblemaTva) line.Explicatie += "#TVA";
                if (problemaBt) line.Explicatie += "#B=T";
                if (partners.DuplicateCustomers.Contains((line.AccountId, line.CustomerId))) line.Explicatie += "#Dubluri";
                if (partners.DuplicateSuppliers.Contains((line.AccountId, line.SupplierId))) line.Explicatie += "#Dubluri";
                cont |= lipsaCont; clasa8 |= isClasa8; customer |= lipsaCustomer; supplier |= lipsaSupplier;
                baza |= line.ProblemaBaza; tva |= line.ProblemaTva; bt |= problemaBt;
            }
            t.ProblemaBaza = baza; t.ProblemaTva = tva;
            if (cont) t.Explicatie += "#Cont";
            if (clasa8) t.Explicatie += "#Clasa8";
            if (customer) t.Explicatie += "#Customer";
            if (supplier) t.Explicatie += "#Supplier";
            if (baza) t.Explicatie += "#Baza";
            if (tva) t.Explicatie += "#TVA";
            if (bt) t.Explicatie += "#B=T";
        }
        return new(gle, xmlTotals, new GleXmlTotals(lines.Count, totalDebit, totalCredit));
    }

    /// <summary>PROCEDURE Actualizare from saft_import_moneda_post.prg.</summary>
    public static string CurrencyFlags(string currencyCode, decimal exchangeRate, decimal amount, decimal currencyAmount, string defaultCurrency)
    {
        if (currencyCode.Trim() == defaultCurrency.Trim()) return "";
        var flags = "";
        if (exchangeRate <= 0) flags += "#Curs";
        if (amount == currencyAmount) flags += "#VAC";
        if (amount > 0 && currencyAmount <= 0) flags += "#VAc";
        if (amount < 0 && currencyAmount >= 0) flags += "#VaC";
        return flags;
    }

    private static decimal Round(decimal v, int digits) => Math.Round(v, digits, MidpointRounding.AwayFromZero);
}
