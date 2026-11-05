namespace SAFTValidator.Application.Declarations;

/// <summary>TaxCodeDetails row from the XML TaxTable (desktop PROCEDURE TaxTable keeps the first TaxType+TaxCode).</summary>
public sealed record TaxCodeInput(long Nid, string TaxType, string TaxCode, string Description, decimal TaxPercentage, decimal BaseRate);
/// <summary>GeneralLedgerEntriesLinesTax row: TaxInformation with the D/C of its GL line.</summary>
public sealed record GlTaxLine(string TaxType, string TaxCode, string Dc, decimal TaxBase, decimal TaxAmount);

public sealed class TaxTableRow
{
    public long Nid { get; set; }
    public string TaxType { get; set; } = "";
    public string TaxCode { get; set; } = "";
    public string TTva { get; set; } = "";
    public bool Tvai { get; set; }
    public bool Tvan { get; set; }
    public decimal Rcd { get; set; }
    public decimal Rcc { get; set; }
    public decimal Sfd { get; set; }
    public decimal Sfc { get; set; }
    public decimal Rcdt { get; set; }
    public decimal Rcct { get; set; }
    public decimal TaxPercentage { get; set; }
    public decimal BaseRate { get; set; }
    public string Description { get; set; } = "";
    public string Explicatie { get; set; } = "";
    public bool Lipsa { get; set; }
}

public sealed record TaxTableResult(IReadOnlyList<TaxTableRow> Detail, IReadOnlyList<TaxTableRow> Totals);

/// <summary>Port of the TaxTable part of desktop Prg/saft_import_calcule.prg (TaxTableInsumare .. SaftWHT).</summary>
public static class TaxTableCalculation
{
    private static readonly HashSet<string> ReverseChargeBase = ["301201", "301202", "301203"];

    public static TaxTableResult Compute(IReadOnlyList<TaxCodeInput> codes, IEnumerable<GlTaxLine> lines, DateOnly today, VatReference reference)
    {
        var saftTva = reference.SaftTva.GroupBy(c => c.TaxCode.Trim()).ToDictionary(g => g.Key, g => g.Last());
        var table = new List<TaxTableRow>();
        foreach (var c in codes)
            if (!table.Any(t => t.TaxType == c.TaxType.Trim() && t.TaxCode == c.TaxCode.Trim()))
                table.Add(new TaxTableRow
                {
                    Nid = c.Nid, TaxType = c.TaxType.Trim(), TaxCode = c.TaxCode.Trim(), Description = c.Description.Trim(),
                    TaxPercentage = c.TaxPercentage, BaseRate = c.BaseRate,
                });

        // TaxInformation.TVAI/TVAN come from SaftTVA (prelucrare.prg 38-43).
        var tagged = lines.Select(l =>
        {
            saftTva.TryGetValue(l.TaxCode.Trim(), out var s);
            return (Line: l with { TaxType = l.TaxType.Trim(), TaxCode = l.TaxCode.Trim() }, Tvai: s?.TIncasare ?? false, Tvan: s?.TvaNeEx ?? false);
        }).ToList();
        var final = tagged.GroupBy(x => (x.Line.TaxType, x.Line.TaxCode, x.Tvai, x.Tvan))
            .Select(g =>
            {
                decimal Sum(string dc, Func<GlTaxLine, decimal> f) => g.Where(x => x.Line.Dc == dc).Sum(x => f(x.Line));
                var rcdt = Sum("D", l => l.TaxAmount);
                // UNION ALL branch: for 301201-301203 the debit base is added to RCDT as well.
                if (ReverseChargeBase.Contains(g.Key.TaxCode)) rcdt += Sum("D", l => l.TaxBase);
                return (g.Key, Rcd: Sum("D", l => l.TaxBase), Rcc: Sum("C", l => l.TaxBase), Rcdt: rcdt, Rcct: Sum("C", l => l.TaxAmount));
            })
            .OrderBy(x => x.Key.TaxType, StringComparer.Ordinal).ThenBy(x => x.Key.TaxCode, StringComparer.Ordinal)
            .ThenBy(x => x.Key.Tvai).ThenBy(x => x.Key.Tvan).ToList();

        foreach (var f in final.Where(f => !table.Any(t => t.TaxType == f.Key.TaxType && t.TaxCode == f.Key.TaxCode)).Select(f => (f.Key.TaxType, f.Key.TaxCode)).Distinct())
            table.Add(new TaxTableRow { TaxType = f.TaxType, TaxCode = f.TaxCode, Lipsa = true });
        // Luat is never set on the desktop, so a later group with the same TaxType+TaxCode overwrites the earlier one.
        foreach (var f in final)
        {
            var row = table.First(t => t.TaxType == f.Key.TaxType && t.TaxCode == f.Key.TaxCode);
            row.Tvai = f.Key.Tvai; row.Tvan = f.Key.Tvan; row.Rcd = f.Rcd; row.Rcc = f.Rcc; row.Rcdt = f.Rcdt; row.Rcct = f.Rcct;
        }
        foreach (var t in table)
        {
            if (saftTva.TryGetValue(t.TaxCode, out var s)) t.TTva = s.TTva.Trim();
            if (t.Rcd - t.Rcc > 0) t.Sfd = t.Rcd - t.Rcc;
            if (t.Rcc - t.Rcd > 0) t.Sfc = t.Rcc - t.Rcd;
            if (t.Lipsa) t.Explicatie = "#Tax";
        }

        var tip = reference.TipTva.Where(x => (x.DeLa is null || x.DeLa <= today) && (x.PanaLa is null || today <= x.PanaLa)).ToList();
        var totals = table.GroupBy(t => (t.TaxType, t.TTva, t.Tvai, t.Tvan, Desc: t.TTva.Length == 0 ? t.Description : ""))
            .Select(g =>
            {
                var last = g.Last(); // VFP GROUP BY keeps the last row for TaxPercentage/BaseRate
                var r = new TaxTableRow
                {
                    TaxType = g.Key.TaxType, TTva = g.Key.TTva, Tvai = g.Key.Tvai, Tvan = g.Key.Tvan, Description = g.Key.Desc,
                    TaxPercentage = last.TaxPercentage, BaseRate = last.BaseRate,
                    Rcd = g.Sum(x => x.Rcd), Rcc = g.Sum(x => x.Rcc), Rcdt = g.Sum(x => x.Rcdt), Rcct = g.Sum(x => x.Rcct),
                };
                if (r.Rcd - r.Rcc > 0) r.Sfd = r.Rcd - r.Rcc;
                if (r.Rcc - r.Rcd > 0) r.Sfc = r.Rcc - r.Rcd;
                if (table.Any(t => t.TaxType == r.TaxType && t.TTva == r.TTva && t.Explicatie.Length > 0)) r.Explicatie = "#Tax";
                if (r.TTva.Length > 0 && tip.LastOrDefault(x => x.XId == r.TTva) is { } tt) r.Description = tt.Denumire;
                return r;
            })
            .OrderBy(r => r.TaxType, StringComparer.Ordinal).ThenBy(r => r.TTva.PadRight(5), StringComparer.Ordinal)
            .ThenBy(r => r.Tvai).ThenBy(r => r.Tvan).ToList();

        var tt2 = VatReference.SaftTt.GroupBy(x => x.TaxType).ToDictionary(g => g.Key, g => g.Last());
        var wht = VatReference.SaftWht.GroupBy(x => x.TaxCode).ToDictionary(g => g.Key, g => g.Last());
        foreach (var t in table)
        {
            if (tt2.TryGetValue(t.TaxType, out var a)) t.Description = a.Denumire2;
            if (saftTva.TryGetValue(t.TaxCode, out var s)) { t.Description = s.Denumire2; t.TaxPercentage = s.PTva; t.TTva = s.TTva.Trim(); }
            if (wht.TryGetValue(t.TaxCode, out var w)) { t.Description = w.Denumire2; t.TaxPercentage = w.Procent; }
        }
        return new(table.OrderBy(t => t.TaxType, StringComparer.Ordinal).ThenBy(t => t.TaxCode, StringComparer.Ordinal).ToList(), totals);
    }
}
