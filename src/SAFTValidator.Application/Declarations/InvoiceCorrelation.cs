namespace SAFTValidator.Application.Declarations;

/// <summary>Invoice line as the desktop builds Sales/PurchaseInvoicesLine (Analitic = partner ID).</summary>
public sealed record InvoiceLineInput(bool Purchase, string? PartyId, string? PartyName, string? TaxCode, decimal? TaxPercentage, decimal? Amount, decimal? TaxAmount, string? AccountId);

public sealed class D394Row
{
    public string Tip { get; set; } = "";
    public string TipPartener { get; set; } = "";
    public decimal Cota { get; set; }
    public string Cod { get; set; } = "";
    public string Denumire { get; set; } = "";
    public long NrFact { get; set; }
    public decimal Baza { get; set; }
    public decimal Tva { get; set; }
    public decimal Baza2 { get; set; }
    public decimal Tva2 { get; set; }
    public decimal BazaD { get; set; }
    public decimal TvaD { get; set; }
    public string Tara { get; set; } = "";
    public string Judet { get; set; } = "";
    public string TipDocument { get; set; } = "";
    public string Cuit { get; set; } = "";
    public string Analitic { get; set; } = "";
    public string Repartizat { get; set; } = "";
    public string Explicatie { get; set; } = "";
    public string Cui { get; set; } = "";
    public string Luna { get; set; } = "";
    public string An { get; set; } = "";
    public bool Saft { get; set; }
    public bool ExcludedFromTotals => Tip == "N" && Saft;
}

public sealed class D390Row
{
    public string Tip { get; set; } = "";
    public string Cod { get; set; } = "";
    public string Denumire { get; set; } = "";
    public decimal Baza { get; set; }
    public decimal Baza2 { get; set; }
    public decimal BazaD { get; set; }
    public string Tara { get; set; } = "";
    public string Analitic { get; set; } = "";
    public string Repartizat { get; set; } = "";
    public string Explicatie { get; set; } = "";
    public string Cui { get; set; } = "";
    public string Luna { get; set; } = "";
    public string An { get; set; } = "";
    public bool Saft { get; set; }
}

public sealed record InvoiceCorrelationResult(IReadOnlyList<D394Row> D394, IReadOnlyList<D390Row> D390);

/// <summary>Port of desktop Prg/saft_import_declaratii.prg lines 65-235 (D3XXA/D3XXV against D394 and D390).</summary>
public static class InvoiceCorrelation
{
    public static InvoiceCorrelationResult Compute(DeclarationHeader? d394Header, IReadOnlyList<D394Op1> d394Ops,
        DeclarationHeader? d390Header, IReadOnlyList<D390Operatie> d390Ops, IEnumerable<InvoiceLineInput> lines, VatReference reference)
    {
        var d394 = d394Ops.Select(o => new D394Row
        {
            Tip = o.Tip, TipPartener = o.TipPartener, Cota = o.Cota, Cod = o.Cod, Denumire = o.Denumire, NrFact = o.NrFact,
            Baza = o.Baza, Tva = o.Tva, Tara = o.Tara, Judet = o.Judet, TipDocument = o.TipDocument,
            Cui = d394Header?.Cui ?? "", Luna = d394Header?.Luna ?? "", An = d394Header?.An ?? "",
        }).ToList();
        foreach (var r in d394)
        {
            r.Cuit = CnpCuiType(r.Cod);
            if (r.TipPartener == "1" || (r.TipPartener == "2" && r.Cuit == "CUI")) r.Analitic = "00" + r.Cod;
            else if (r.TipPartener == "2" && r.Cuit == "CNP") r.Analitic = "03" + r.Cod;
        }
        var d390 = d390Ops.Select(o => new D390Row
        {
            Tip = o.Tip, Tara = o.Tara, Cod = o.Cod, Denumire = o.Denumire, Baza = o.Baza, Analitic = "01" + o.Tara + o.Cod,
            Cui = d390Header?.Cui ?? "", Luna = d390Header?.Luna ?? "", An = d390Header?.An ?? "",
        }).ToList();

        var codes = reference.SaftTva.GroupBy(c => c.TaxCode.Trim()).ToDictionary(g => g.Key, g => g.Last());
        var enriched = lines.Select(l =>
        {
            codes.TryGetValue((l.TaxCode ?? "").Trim(), out var code);
            // Invoice lines take pTVA, tIncasare, tInversa, Servicii from SaftTVA (prelucrare.prg 492-500, 579-589).
            // The current desktop takes Servicii from SaftTVA only (VWR/Uhlmann: goods code on a 6xx account stay Tip A).
            var servicii = code?.Servicii ?? false;
            return (Line: l, Cota: code?.PTva ?? l.TaxPercentage ?? 0m, TIncasare: code?.TIncasare ?? false, TInversa: code?.TInversa ?? false, Servicii: servicii);
        }).ToList();

        var purchases = Group(enriched.Where(x => x.Line.Purchase), purchase: true);
        foreach (var a in purchases)
        {
            if (FindTtac(d394, a.Tip, a.TipPartener, a.Analitic, a.Cota) is { } byKey) AddD394(byKey, a);
            else if (FindTtd(d394, a.Tip, a.TipPartener, a.Denumire) is { } byName) AddD394(byName, a);
            else if (FindTa(d390, a.Tip, a.Analitic) is { } eu) AddD390(eu, a, "D390");
            else if (FindTa(d390, a.Tip, a.Analitic2) is { } swapped) AddD390(swapped, a, "#D390");
        }

        var sales = Group(enriched.Where(x => !x.Line.Purchase), purchase: false);
        foreach (var v in sales)
        {
            if (FindTtac(d394, v.Tip, "1", v.Analitic, v.Cota) is { } k1) AddD394(k1, v);
            else if (FindTtac(d394, v.Tip, "2", v.Analitic, v.Cota) is { } k2) AddD394(k2, v);
            else if (FindTtd(d394, v.Tip, "2", v.Denumire) is { } byName)
            {
                // Vicos: a name match only counts for taxed CUI partners; otherwise the CASE still ends here.
                if (v.Cota > 0 && v.Cuit == "CUI") AddD394(byName, v);
            }
            else if (FindTa(d390, v.Tip, v.Analitic) is { } eu) AddD390(eu, v, "D390");
            else if (FindTa(d390, v.Tip, v.Analitic2) is { } swapped) AddD390(swapped, v, "#D390");
        }

        // Unmatched non-EU (02/06) groups are added and counted in the totals but not flagged (CRIDA: PROVET, ZOIZO); unmatched EU
        // partners (01/05) are flagged (6472592: COWMANAGER).
        static bool Foreign(string a) => a.StartsWith("02") || a.StartsWith("06");
        foreach (var g in purchases.Where(g => g.Repartizat.Length == 0)) d394.Add(SaftRow(g));
        foreach (var g in sales.Where(g => g.Repartizat.Length == 0 && !(g.Analitic.StartsWith("00") && g.Cuit == "CUI" && g.Cota == 0))) d394.Add(SaftRow(g));

        foreach (var r in d394) { r.BazaD = r.Baza - r.Baza2; r.TvaD = r.Tva - r.Tva2; }
        foreach (var r in d390) r.BazaD = r.Baza - r.Baza2;
        if (d394Ops.Count > 0)
        {
            foreach (var r in d394.Where(r => !r.ExcludedFromTotals && !(r.Saft && Foreign(r.Analitic))))
            {
                if (Math.Abs(r.BazaD) > 1) r.Explicatie += "#Baza";
                if (Math.Abs(r.TvaD) > 1) r.Explicatie += "#TVA";
            }
            foreach (var r in d394.Where(r => r.Repartizat.StartsWith('#'))) r.Explicatie += r.Repartizat;
        }
        if (d390Ops.Count > 0)
        {
            foreach (var r in d390.Where(r => !(r.Tip == "N" && r.Saft) && Math.Abs(r.BazaD) > 1)) r.Explicatie += "#Baza";
            foreach (var r in d390.Where(r => r.Repartizat.StartsWith('#'))) r.Explicatie += r.Repartizat;
        }
        return new(d394, d390);
    }

    /// <summary>Port of desktop _CNP_CUI_T.</summary>
    public static string CnpCuiType(string? code)
    {
        var c = (code ?? "").Trim();
        if (c.Any(ch => !char.IsAsciiDigit(ch) && ch != '*')) return "";
        if (c.Length == 13 && IsCnp(c)) return "CNP";
        if (c.Length is > 0 and < 13 && IsCui(c)) return "CUI";
        return "";
    }

    /// <summary>Port of desktop _CUI: text after the first "*" is ignored.</summary>
    public static bool IsCui(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var stars = value.Count(ch => ch == '*');
        var c = value.Trim();
        if (c.Length - stars > 10) return false;
        if (c.StartsWith('0')) return false;
        for (var i = 0; i < c.Length; i++)
        {
            if (c[i] == '*') { c = c[..i]; break; }
            if (!char.IsAsciiDigit(c[i])) return false;
        }
        const string key = "753217532";
        var sum = 0;
        // Body digits reversed (without the control digit) times the reversed key.
        for (var i = 0; i < c.Length - 1; i++) sum += (c[c.Length - 2 - i] - '0') * (key[key.Length - 1 - i] - '0');
        var control = sum * 10 % 11;
        if (control == 10) control = 0;
        // VFP VAL(SUBSTR("",0)) is 0, so a CUI that starts with "*" passes.
        var last = c.Length == 0 ? 0 : c[^1] - '0';
        return control == last;
    }

    /// <summary>Port of desktop _CNP.</summary>
    public static bool IsCnp(string? value)
    {
        var c = (value ?? "").Trim();
        if (c.Length != 13) return false;
        // ALLTRIM(lcCNP) = "0" under SET EXACT OFF is a prefix test: any CNP starting with 0 is rejected.
        if (c.StartsWith('0')) return false;
        int V(int i) => char.IsAsciiDigit(c[i]) ? c[i] - '0' : 0; // VAL("*") = 0
        int[] weights = [2, 7, 9, 1, 4, 6, 3, 5, 8, 2, 7, 9];
        var sum = 0;
        for (var i = 0; i < 12; i++) sum += V(i) * weights[i];
        var control = sum % 11;
        if (control == 10) control = 1;
        return control == V(12);
    }

    private sealed class Agg
    {
        public string Analitic = "", Analitic2 = "", TipPartener = "", Tip = "", Cuit = "", Denumire = "", Repartizat = "";
        public decimal Cota, Baza, Tva;
        public bool TIncasare, TInversa, Servicii;
    }

    private static List<Agg> Group(IEnumerable<(InvoiceLineInput Line, decimal Cota, bool TIncasare, bool TInversa, bool Servicii)> lines, bool purchase)
    {
        var groups = lines.GroupBy(x => ((x.Line.PartyId ?? "").Trim(), x.Cota, purchase ? (x.Cota != 0 ? "1" : "2") : " ", x.TIncasare, x.TInversa, x.Servicii))
            .Select(g =>
            {
                var last = g.Last();
                return new Agg
                {
                    Analitic = g.Key.Item1, Analitic2 = g.Key.Item1, Cota = g.Key.Cota, TipPartener = g.Key.Item3,
                    TIncasare = g.Key.TIncasare, TInversa = g.Key.TInversa, Servicii = g.Key.Servicii, // the current desktop keeps goods and services apart (ROCHLING 300204 / 300704)
                    Denumire = (last.Line.PartyName ?? "").Trim(),
                    Baza = Round(g.Sum(x => x.Line.Amount ?? 0m)), Tva = Round(g.Sum(x => x.Line.TaxAmount ?? 0m)),
                };
            })
            .OrderBy(a => a.Analitic, StringComparer.Ordinal).ThenBy(a => a.Cota).ThenBy(a => a.TipPartener, StringComparer.Ordinal)
            .ThenBy(a => a.TIncasare).ThenBy(a => a.TInversa).ToList();
        foreach (var a in groups)
        {
            var prefix = a.Analitic.Length >= 2 ? a.Analitic[..2] : a.Analitic;
            var rest = a.Analitic.Length > 2 ? a.Analitic[2..] : "";
            if (prefix is "00" or "03") a.Cuit = CnpCuiType(rest);
            a.Analitic2 = prefix switch { "05" => "01" + rest, "06" => "02" + rest, "01" => "05" + rest, "02" => "06" + rest, _ => a.Analitic };
            a.Tip = purchase ? PurchaseTip(a, prefix) : SalesTip(a, prefix);
        }
        return groups;
    }

    private static string PurchaseTip(Agg a, string prefix)
    {
        if (a.TipPartener == "2" && a.Cota == 0) return "N";
        if (prefix is "01" or "05") return a.Servicii ? "S" : "A";
        if (prefix is "02" or "06") return "X";
        if (a.TInversa) return "C";
        if (a.TIncasare) return "AI";
        return "A";
    }

    private static string SalesTip(Agg a, string prefix)
    {
        if (a.TInversa) return "V";
        if (prefix == "01") return a.Servicii ? "P" : "L";
        if (prefix is "05" or "02" or "06") return "L";
        return "L";
    }

    private static D394Row? FindTtac(List<D394Row> rows, string tip, string tp, string analitic, decimal cota) =>
        rows.FirstOrDefault(r => r.Tip == tip && r.TipPartener == tp && r.Analitic == analitic && Math.Round(r.Cota, 2) == Math.Round(cota, 2));
    private static D394Row? FindTtd(List<D394Row> rows, string tip, string tp, string denumire) =>
        rows.FirstOrDefault(r => r.Tip == tip && r.TipPartener == tp && r.Denumire == denumire);
    private static D390Row? FindTa(List<D390Row> rows, string tip, string analitic) =>
        rows.FirstOrDefault(r => r.Tip == tip && r.Analitic == analitic);

    private static void AddD394(D394Row row, Agg a) { row.Baza2 += a.Baza; row.Tva2 += a.Tva; row.Repartizat = "D394"; a.Repartizat = "D394"; }
    private static void AddD390(D390Row row, Agg a, string mark) { row.Baza2 += a.Baza; row.Repartizat = mark; a.Repartizat = mark; }

    private static D394Row SaftRow(Agg a) => new()
    {
        Tip = a.Tip, TipPartener = a.TipPartener, Cota = a.Cota, Cod = a.Analitic.Length > 2 ? a.Analitic[2..] : "",
        Baza2 = a.Baza, Tva2 = a.Tva, Cuit = a.Cuit, Saft = true, Analitic = a.Analitic, Denumire = a.Denumire,
    };

    private static decimal Round(decimal v) => Math.Round(v, 0, MidpointRounding.AwayFromZero);
}
