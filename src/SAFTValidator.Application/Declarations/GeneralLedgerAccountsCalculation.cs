using System.Text.Json;

namespace SAFTValidator.Application.Declarations;

public sealed record PlanContRow(string Cont, int Csa, int Apb, bool Implicit, bool Scua, string Denumire);

/// <summary>Desktop chart of accounts dbf/PlanCont (see tools/vfp-reference).</summary>
public static class PlanCont
{
    private static readonly Lazy<IReadOnlyDictionary<string, PlanContRow>> Rows = new(() =>
    {
        var asm = typeof(PlanCont).Assembly;
        var name = asm.GetManifestResourceNames().Single(n => n.EndsWith("plancont.json", StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(name)!;
        var rows = JsonSerializer.Deserialize<List<PlanContRow>>(stream) ?? [];
        return rows.GroupBy(r => r.Cont).ToDictionary(g => g.Key, g => g.First());
    });
    public static IReadOnlyDictionary<string, PlanContRow> All => Rows.Value;

    private static PlanContRow? Implicit(string account)
    {
        var c = account.Trim();
        for (var i = c.Length; i >= 1; i--)
            if (All.TryGetValue(c[..i], out var p) && p.Implicit) return p;
        return null;
    }

    /// <summary>Procedure AccountType: longest implicit prefix in PlanCont.</summary>
    public static string AccountType(string account) => Implicit(account)?.Apb switch { 1 => "Activ", 2 => "Pasiv", 3 => "Bifunctional", _ => "" };
    /// <summary>Procedure AccountDescription.</summary>
    public static string AccountDescription(string account) => Implicit(account)?.Denumire ?? "";
}

public sealed record AccountInput(string AccountId, string? Description, string? StandardAccountId, string? AccountType, decimal Sid, decimal Sic, decimal Sfd, decimal Sfc);
/// <summary>Per-account movements: GL lines (RCD/RCC), invoice lines (FCD/FCC), payments (PCD/PCC).</summary>
public sealed record AccountMovements(decimal Rcd, decimal Rcc, decimal Fcd, decimal Fcc, decimal Pcd, decimal Pcc);

/// <summary>prelucrare.prg 157-174: account flags derived from Customers/Suppliers.</summary>
public sealed record PartnerAccountFlags(IReadOnlySet<string> MissingCustomer, IReadOnlySet<string> MissingSupplier,
    IReadOnlySet<string> CustomersWithExplicatie, IReadOnlySet<string> SuppliersWithExplicatie);

public sealed class GlaRow
{
    public string AccountId { get; set; } = "";
    public string StandardId { get; set; } = "";
    public string Denumire { get; set; } = "";
    public string AccountDescription { get; set; } = "";
    public decimal Sid { get; set; }
    public decimal Sic { get; set; }
    public decimal Rcd { get; set; }
    public decimal Rcc { get; set; }
    public decimal Sfd { get; set; }
    public decimal Sfc { get; set; }
    public decimal Ncd { get; set; }
    public decimal Ncc { get; set; }
    public decimal Pcd { get; set; }
    public decimal Pcc { get; set; }
    public decimal Fcd { get; set; }
    public decimal Fcc { get; set; }
    public decimal Dcd { get; set; }
    public decimal Dcc { get; set; }
    public string Explicatie { get; set; } = "";
    public string AccountType { get; set; } = "";
    public bool ESintetic { get; set; }
    public bool EAnalitic { get; set; }
    public bool LipsaCont { get; set; }
    public bool Clasa8 => string.CompareOrdinal(AccountId, "8") >= 0;
}

public sealed record GlaTotals(decimal Sid, decimal Sic, decimal Rcd, decimal Rcc, decimal Sfd, decimal Sfc)
{
    public static GlaTotals Of(IEnumerable<GlaRow> rows)
    {
        var list = rows.ToList();
        return new(list.Sum(r => r.Sid), list.Sum(r => r.Sic), list.Sum(r => r.Rcd), list.Sum(r => r.Rcc), list.Sum(r => r.Sfd), list.Sum(r => r.Sfc));
    }
}

/// <summary>
/// Port of the GeneralLedgerAccounts part of desktop Prg/saft_import_calcule.prg (rulaje, #Multiplu, synthetic
/// roll-up with llTotalSintetice, AccountType/Denumire, DCD/DCC) and the GLA flags from saft_import_prelucrare.prg.
/// </summary>
public static class GeneralLedgerAccountsCalculation
{
    public static IReadOnlyList<GlaRow> Compute(IReadOnlyList<AccountInput> accounts, IReadOnlyDictionary<string, AccountMovements> movements,
        IEnumerable<string> referencedAccounts, bool totalSintetice = true, PartnerAccountFlags? partners = null)
    {
        // GeneralLedgerAccounts(): XML accounts; StandardID = StandardAccountID (prelucrare 887).
        var rows = accounts.Select(a => new GlaRow
        {
            AccountId = a.AccountId.Trim(), StandardId = (a.StandardAccountId ?? "").Trim(), AccountDescription = (a.Description ?? "").Trim(),
            AccountType = (a.AccountType ?? "").Trim(), Sid = a.Sid, Sic = a.Sic, Sfd = a.Sfd, Sfc = a.Sfc,
        }).ToList();
        // Journal/SalesInvoices/PurchaseInvoices/Payments: accounts used but missing from MasterFiles (AccountsProblems).
        var known = rows.Select(r => r.AccountId).ToHashSet(StringComparer.Ordinal);
        foreach (var id in referencedAccounts.Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().Where(x => !known.Contains(x)))
        {
            rows.Add(new GlaRow { AccountId = id, LipsaCont = true });
            known.Add(id);
        }

        AccountMovements M(string id) => movements.TryGetValue(id, out var m) ? m : new(0, 0, 0, 0, 0, 0);
        foreach (var r in rows) { r.ESintetic = false; r.EAnalitic = true; }
        foreach (var g in rows.GroupBy(r => r.AccountId).ToList())
        {
            var m = M(g.Key);
            var list = g.ToList();
            if (list.Count == 1)
            {
                var r = list[0];
                r.Rcd = m.Rcd; r.Rcc = m.Rcc; r.ESintetic = false; r.EAnalitic = false;
                r.Fcd = m.Fcd; r.Fcc = m.Fcc; r.Pcd = m.Pcd; r.Pcc = m.Pcc;
            }
            else
            {
                var multi = rows.FirstOrDefault(r => r.AccountId == g.Key && r.StandardId == "#Multiplu");
                if (multi is null) { multi = new GlaRow { AccountId = g.Key, StandardId = "#Multiplu", ESintetic = true }; rows.Add(multi); }
                multi.Rcd = m.Rcd; multi.Rcc = m.Rcc;
                multi.Sid = list.Sum(r => r.Sid); multi.Sic = list.Sum(r => r.Sic); multi.Sfd = list.Sum(r => r.Sfd); multi.Sfc = list.Sum(r => r.Sfc);
                multi.Fcd = m.Fcd; multi.Fcc = m.Fcc; multi.Pcd = m.Pcd; multi.Pcc = m.Pcc;
            }
        }
        foreach (var r in rows)
        {
            if (!PlanCont.All.TryGetValue(r.AccountId, out var p)) continue;
            if (p.Csa == 2) r.ESintetic = true;
            if (p.Csa == 3) r.EAnalitic = true;
        }

        if (totalSintetice)
        {
            foreach (var g in RollUp(rows, 4))
                if (FirstById(rows, g.Id) is { ESintetic: true } s) { s.Rcd += g.Rcd; s.Rcc += g.Rcc; }
            foreach (var g in RollUp(rows, 3))
            {
                var tip = PlanCont.All.TryGetValue(g.Id, out var p) ? p.Apb switch { 1 => "Activ", 2 => "Pasiv", _ => "Bifunctional" } : "";
                if (FirstById(rows, g.Id) is { ESintetic: true } s)
                {
                    s.Rcd += g.Rcd; s.Rcc += g.Rcc;
                    // VFP REPLACE assigns left to right, so each GetSold sees the fields already replaced.
                    s.Sid = GetSold(tip, "SID", s.Sid, s.Sic);
                    s.Sic = GetSold(tip, "SIC", s.Sid, s.Sic);
                    s.Sfd = GetSold(tip, "SFD", s.Sfd, s.Sfc);
                    s.Sfc = GetSold(tip, "SFC", s.Sfd, s.Sfc);
                }
                else
                {
                    rows.Add(new GlaRow
                    {
                        AccountId = g.Id, StandardId = "#Sintetice3", ESintetic = true, AccountType = tip,
                        Sid = GetSold(tip, "SID", g.Sid, g.Sic), Sic = GetSold(tip, "SIC", g.Sid, g.Sic), Rcd = g.Rcd, Rcc = g.Rcc,
                        Sfd = GetSold(tip, "SFD", g.Sfd, g.Sfc), Sfc = GetSold(tip, "SFC", g.Sfd, g.Sfc),
                    });
                }
            }
        }

        foreach (var r in rows)
        {
            if (r.AccountType.Length == 0) r.AccountType = PlanCont.AccountType(r.AccountId);
            if (r.Denumire.Length == 0) r.Denumire = PlanCont.AccountDescription(r.AccountId);
            if (r.AccountDescription.Length > 0 && !r.ESintetic && !r.EAnalitic) r.Denumire = r.AccountDescription;
            if (!r.EAnalitic)
            {
                var d = (r.Sid - r.Sic) + (r.Rcd - r.Rcc) - (r.Sfd - r.Sfc);
                var c = (r.Sic - r.Sid) + (r.Rcc - r.Rcd) - (r.Sfc - r.Sfd);
                if (r.AccountType == "Activ") r.Dcd = d;
                if (r.AccountType == "Pasiv") r.Dcc = c;
                if (r.AccountType == "Bifunctional") { if (d > 0) r.Dcd = d; if (c > 0) r.Dcc = c; }
            }
            if (r.Clasa8) { r.Dcd = 0; r.Dcc = 0; }
            if (r.Dcd != 0) r.Explicatie += "#DCD";
            if (r.Dcc != 0) r.Explicatie += "#DCC";
            // prelucrare.prg 163-165 run after saft_import_calcule.
            if (r.Clasa8 && (r.Rcd != 0 || r.Rcc != 0)) r.Explicatie += "#Clasa8";
            if (r.LipsaCont) r.Explicatie += "#Cont";
            if (partners is null) continue;
            var lc = partners.MissingCustomer.Contains(r.AccountId);
            var ls = partners.MissingSupplier.Contains(r.AccountId);
            if (lc || ls) r.Explicatie += "#Analitice";
            if (lc) r.Explicatie += "#Customer";
            if (ls) r.Explicatie += "#Supplier";
            if (partners.CustomersWithExplicatie.Contains(r.AccountId)) r.Explicatie += "#Customers";
            if (partners.SuppliersWithExplicatie.Contains(r.AccountId)) r.Explicatie += "#Suppliers";
        }
        return rows.OrderBy(r => r.AccountId, StringComparer.Ordinal).ThenBy(r => r.StandardId, StringComparer.Ordinal).ToList();
    }

    /// <summary>GeneralLedgerAccountsTotals: synthetic rows only when TotalSintetice; class 0 = all, 7 = &lt;"8", 8 = &gt;="8".</summary>
    public static GlaTotals Totals(IEnumerable<GlaRow> rows, int clase, bool totalSintetice = true) =>
        GlaTotals.Of(rows.Where(r => (!totalSintetice || r.ESintetic) && clase switch { 7 => !r.Clasa8, 8 => r.Clasa8, _ => true }));

    /// <summary>Function GetSold from saft_import_calcule.prg.</summary>
    public static decimal GetSold(string tip, string field, decimal d, decimal c) => field switch
    {
        "SID" or "SFD" => tip == "Activ" ? d - c : tip == "Pasiv" ? 0 : tip == "Bifunctional" && d - c >= 0 ? d - c : 0,
        "SIC" or "SFC" => tip == "Activ" ? 0 : tip == "Pasiv" ? c - d : tip == "Bifunctional" && c - d >= 0 ? c - d : 0,
        _ => 0,
    };

    private sealed record Group(string Id, decimal Sid, decimal Sic, decimal Rcd, decimal Rcc, decimal Sfd, decimal Sfc);

    private static List<Group> RollUp(List<GlaRow> rows, int length) =>
        rows.Where(r => !r.ESintetic)
            .GroupBy(r => r.AccountId.Length > length ? r.AccountId[..length] : r.AccountId)
            .Select(g => new Group(g.Key, g.Sum(r => r.Sid), g.Sum(r => r.Sic), g.Sum(r => r.Rcd), g.Sum(r => r.Rcc), g.Sum(r => r.Sfd), g.Sum(r => r.Sfc)))
            .OrderBy(g => g.Id, StringComparer.Ordinal).ToList();

    // With an AccountID repeated in MasterFiles (6472592: 4428 / 4428.Avize) the roll-up lands on the synthetic #Multiplu row, as on the desktop.
    private static GlaRow? FirstById(List<GlaRow> rows, string id) => rows.FirstOrDefault(r => r.AccountId == id && r.ESintetic) ?? rows.FirstOrDefault(r => r.AccountId == id);

}
