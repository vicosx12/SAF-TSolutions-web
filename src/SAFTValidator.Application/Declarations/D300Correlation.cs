namespace SAFTValidator.Application.Declarations;

/// <summary>GeneralLedgerEntriesLinesTax row: tax information joined to its GL line (AccountID, DC, Amount).</summary>
public sealed record GlTaxRow(string? TaxCode, decimal? TaxPercentage, string? AccountId, string? Dc, decimal? Amount, decimal? TaxBase, decimal? TaxAmount);
public sealed record GlAccountBalance(string? StandardAccountId, decimal OpeningDebit, decimal OpeningCredit, decimal ClosingDebit = 0, decimal ClosingCredit = 0, string AccountType = "");

public sealed class D300Row
{
    public string TTva { get; init; } = "";
    public string TTvaP { get; set; } = "";
    public string Grupa { get; set; } = "";
    public string Denumire { get; set; } = "";
    public decimal Baza { get; set; }
    public decimal Tva { get; set; }
    public decimal Baza2 { get; set; }
    public decimal Tva2 { get; set; }
    public decimal BazaD { get; set; }
    public decimal TvaD { get; set; }
    public bool EFormula { get; set; }
    public bool Saft { get; init; }
    public string Explicatie { get; set; } = "";
    public string Cui { get; set; } = "";
    public string Luna { get; set; } = "";
    public string An { get; set; } = "";
    public string TipDecont { get; set; } = "";
    public decimal ProRata { get; set; }
}

/// <summary>Port of PROCEDURE D300, D300T and D300P from desktop Prg/saft_import_declaratii.prg.</summary>
public static class D300Correlation
{
    // (tTVA, Baza attribute, TVA attribute) in desktop INSERT order.
    private static readonly (string TTva, string? Baza, string? Tva)[] Layout =
    [
        ("01","R1_1",null),("02","R2_1",null),("03","R3_1",null),("03.1","R3_1_1",null),("04","R4_1",null),
        ("05","R5_1","R5_2"),("05.1","R5_1_1","R5_1_2"),("06","R6_1","R6_2"),("07","R7_1","R7_2"),("07.1","R7_1_1","R7_1_2"),("08","R8_1","R8_2"),
        ("09","R9_1","R9_2"),("10","R10_1","R10_2"),("11","R11_1","R11_2"),("12","R12_1","R12_2"),("12.1","R12_1_1","R12_1_2"),("12.2","R12_2_1","R12_2_2"),("12.3","R12_3_1","R12_3_2"),
        ("13","R13_1",null),("14","R14_1",null),("15","R15_1",null),("16","R16_1","R16_2"),
        ("17","R64_1","R64_2"),("18","R65_1","R65_2"),
        ("19","R17_1","R17_2"),("20","R18_1","R18_2"),("20.1","R18_1_1","R18_1_2"),
        ("21","R19_1","R19_2"),("22","R20_1","R20_2"),("22.1","R20_1_1","R20_1_2"),
        ("23","R21_1","R21_2"),("24","R22_1","R22_2"),("25","R23_1","R23_2"),("26","R24_1","R24_2"),("27","R25_1","R25_2"),
        ("27.1","R25_1_1","R25_1_2"),("27.2","R25_2_1","R25_2_2"),("27.3","R25_3_1","R25_3_2"),
        ("28",null,"R43_2"),("29",null,"R44_2"),("30","R26_1",null),("30.1","R26_1_1",null),("31","R27_1","R27_2"),
        ("32",null,"R28_2"),("33",null,"R29_2"),("34","R30_1","R30_2"),
        ("35",null,"R31_2"),("36",null,"R32_2"),("37",null,"R33_2"),("38",null,"R34_2"),("39",null,"R35_2"),("40",null,"R36_2"),("41",null,"R37_2"),("42",null,"R38_2"),
        ("43",null,"R39_2"),("44",null,"R40_2"),("45",null,"R41_2"),("46",null,"R42_2"),
        ("A","Valoare_A","TVA_A"),("B","Valoare_B","TVA_B"),
    ];

    public static IReadOnlyList<D300Row> Compute(D300Declaration? declaration, DateOnly periodStart,
        IEnumerable<GlTaxRow> taxRows, IReadOnlyList<GlAccountBalance> accounts, VatReference reference)
    {
        var rows = new List<D300Row>();
        D300Row? Find(string tTva) => rows.FirstOrDefault(r => r.TTva == tTva);
        D300Row FindOrAdd(string tTva)
        {
            if (Find(tTva) is { } existing) return existing;
            var added = new D300Row { TTva = tTva, Saft = true };
            rows.Add(added);
            return added;
        }

        foreach (var (tTva, baza, tva) in Layout)
        {
            rows.Add(new D300Row
            {
                TTva = tTva,
                Baza = baza is null || declaration is null ? 0m : declaration[baza],
                Tva = tva is null || declaration is null ? 0m : declaration[tva],
            });
        }
        // Vicos 19.07.2023: rows 42/43 SAF-T VAT from the opening balance of 4424 / 4423. The current desktop leaves them empty on the
        // August 2025 form, where row 43 has another meaning (CRIDA 09.2026: 4423 opening 272712, desktop TVA2 0).
        if (periodStart < new DateOnly(2025, 8, 1))
        {
        if (accounts.FirstOrDefault(a => StartsWith(a.StandardAccountId, "4424")) is { } a4424)
            Find("42")!.Tva2 = Round(a4424.OpeningDebit - a4424.OpeningCredit);
        if (accounts.FirstOrDefault(a => StartsWith(a.StandardAccountId, "4423")) is { } a4423)
            Find("43")!.Tva2 = Round(a4423.OpeningCredit - a4423.OpeningDebit);
        }

        // Update D300 Set Tva2 = Sold('4428.4426', 'D') Where tTVA="B": Sold returns Floor(SFD), SFD as GetSold computes it from the account type.
        if (accounts.FirstOrDefault(a => (a.StandardAccountId ?? "").Trim() == "4428.4426") is { } neex && Find("B") is { } rowB)
            rowB.Tva2 = Math.Floor(ClosingDebitBalance(neex));

        var tip = reference.TipTva.Where(t => (t.DeLa is null || t.DeLa <= periodStart) && (t.PanaLa is null || periodStart <= t.PanaLa)).ToList();
        foreach (var row in rows)
        {
            if (tip.LastOrDefault(t => t.XId == row.TTva) is not { } t) continue;
            row.EFormula = t.HasFormula; row.TTvaP = t.XIdP; row.Denumire = t.Denumire; row.Grupa = t.Grupa;
        }

        var codes = reference.SaftTva.GroupBy(c => c.TaxCode.Trim()).ToDictionary(g => g.Key, g => g.Last());
        var lines = taxRows.Select(r =>
        {
            codes.TryGetValue((r.TaxCode ?? "").Trim(), out var code);
            var pct = r.TaxPercentage.GetValueOrDefault();
            if (pct == 0 && code is not null) pct = code.PTva;
            return new Line(code?.TTva.Trim() ?? "", r.TaxCode?.Trim() ?? "", code?.TIncasare ?? false, pct,
                (r.AccountId ?? "").Trim(), (r.Dc ?? "").Trim(), r.Amount ?? 0m, r.TaxBase ?? 0m, TaxAmountOf(r));
        }).Where(l => l.TTva.Length > 0 && !l.Tvai).ToList();

        // Vicos 06.07.2023: discounts on 609/767 with negative VAT.
        var regular = lines.Where(l => !StartsWith(l.AccountId, "4428")).Select(l =>
            (StartsWith(l.AccountId, "609") || StartsWith(l.AccountId, "767")) && l.TaxAmount < 0
                ? l with { Amount = -l.Amount, TaxBase = -l.TaxBase } : l);
        foreach (var g in regular.GroupBy(l => (l.TTva, l.TaxCode, l.Tvai, l.TaxPercentage)).OrderBy(g => g.Key.TTva, StringComparer.Ordinal))
        {
            var row = FindOrAdd(g.Key.TTva);
            if (g.Key.TaxPercentage != 0)
            {
                row.Baza2 += Round(Sum(g, "D", l => l.TaxBase)) + Round(Sum(g, "C", l => l.TaxBase));
                row.Tva2 += Round(Sum(g, "D", l => l.TaxAmount)) + Round(Sum(g, "C", l => l.TaxAmount));
            }
            else if (row.Grupa.Contains('A')) row.Baza2 += Round(Sum(g, "D", l => l.Amount));
            else if (row.Grupa.Contains('V')) row.Baza2 += Round(Sum(g, "C", l => l.Amount));
        }

        // 4428 lines without TaxAmount: VAT is the line amount, base is derived from the rate.
        var vatOnly = lines.Where(l => StartsWith(l.AccountId, "4428") && l.TaxAmount == 0);
        foreach (var g in vatOnly.GroupBy(l => (l.TTva, l.TaxCode, l.Tvai, l.TaxPercentage)).OrderBy(g => g.Key.TTva, StringComparer.Ordinal))
        {
            var rcdt = Round(Sum(g, "D", l => l.Amount));
            var rcct = Round(Sum(g, "C", l => l.Amount));
            var pct = g.Key.TaxPercentage;
            var row = FindOrAdd(g.Key.TTva);
            row.Baza2 += (rcdt != 0 && pct != 0 ? Round(rcdt * (100m / pct)) : 0m) + (rcct != 0 && pct != 0 ? Round(rcct * (100m / pct)) : 0m);
            row.Tva2 += rcdt + rcct;
        }

        // D300T: dotted sub-rows roll into their two-character parent.
        foreach (var (target, b2, t2) in rows.Where(r => r.TTva.Contains('.')).Select(r => (r.TTva[..Math.Min(2, r.TTva.Length)], r.Baza2, r.Tva2)).ToList())
        {
            var row = FindOrAdd(target); row.Baza2 += b2; row.Tva2 += t2;
        }
        // D300P: rows with tTVAP receive the SAF-T values of the row they reference.
        var parents = rows.Where(r => r.TTvaP.Length > 0)
            .SelectMany(child => rows.Where(p => p.TTva == child.TTvaP).Select(p => (child.TTva, p.Baza2, p.Tva2))).ToList();
        foreach (var (target, b2, t2) in parents)
        {
            var row = FindOrAdd(target); row.Baza2 += b2; row.Tva2 += t2;
        }

        foreach (var row in rows)
        {
            if (declaration is not null)
            {
                row.Cui = declaration.Cui; row.Luna = declaration.Luna; row.An = declaration.An;
                row.TipDecont = declaration.TipDecont; row.ProRata = declaration.ProRata;
            }
            if (!row.EFormula) { row.BazaD = row.Baza - row.Baza2; row.TvaD = row.Tva - row.Tva2; }
            if (declaration is not null)
            {
                if (row.BazaD != 0) row.Explicatie += "#Baza";
                if (row.TvaD != 0) row.Explicatie += "#TVA";
            }
        }
        // Desktop grid is ordered by INDEX ON tTVA (C(5), blank padded).
        return rows.OrderBy(r => r.TTva.PadRight(5), StringComparer.Ordinal).ToList();
    }

    // A VAT line posted on 4426/4427 without TaxAmount carries the VAT as the line amount; the current desktop counts it
    // (CRIDA 09.2026: 13 lines on 4426 with 301104, 17447.54 = desktop row 24 TVA2 minus the TaxAmount total).
    private static decimal TaxAmountOf(GlTaxRow r) =>
        (r.TaxAmount ?? 0m) == 0m && (StartsWith(r.AccountId, "4426") || StartsWith(r.AccountId, "4427")) ? r.Amount ?? 0m : r.TaxAmount ?? 0m;

    private sealed record Line(string TTva, string TaxCode, bool Tvai, decimal TaxPercentage, string AccountId, string Dc, decimal Amount, decimal TaxBase, decimal TaxAmount);
    private static decimal Sum(IEnumerable<Line> lines, string dc, Func<Line, decimal> value) => lines.Where(l => l.Dc == dc).Sum(value);
    // VFP ROUND(x, 0) rounds half away from zero.
    private static decimal Round(decimal value) => Math.Round(value, 0, MidpointRounding.AwayFromZero);
    // VFP string "=" with SET EXACT OFF is a prefix match.
    // saft_import_calcule.prg GetSold(tcTip, 'SFD', ...).
    private static decimal ClosingDebitBalance(GlAccountBalance a)
    {
        var d = a.ClosingDebit - a.ClosingCredit;
        return a.AccountType.Trim() switch { "Activ" => d, "Pasiv" => 0m, "Bifunctional" => d >= 0 ? d : 0m, _ => 0m };
    }

    private static bool StartsWith(string? value, string prefix) => (value ?? "").Trim().StartsWith(prefix, StringComparison.Ordinal);
}
