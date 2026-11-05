namespace SAFTValidator.Application.Declarations;

public sealed record PartyInput(string AccountId, string PartyId, string? Name, string? RegistrationNumber, decimal Sid, decimal Sic, decimal Sfd, decimal Sfc);
/// <summary>GL line movements grouped by account and partner IDs (DC resolved like the GLE grid).</summary>
public sealed record GlPartnerMovement(string AccountId, string? CustomerId, string? SupplierId, decimal Rcd, decimal Rcc);
/// <summary>Invoice (Amount+TaxAmount) or payment amounts grouped by invoice/payment account and partner.</summary>
public sealed record PartnerAmounts(string AccountId, string PartyId, decimal Debit, decimal Credit);

public sealed class PartnerRow
{
    public string AccountId { get; set; } = "";
    public string PartyId { get; set; } = "";
    public string Denumire { get; set; } = "";
    public string RegistrationNumber { get; set; } = "";
    public string StandardId { get; set; } = "";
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
    public bool Missing { get; set; }
    public bool LipsaCont { get; set; }
    /// <summary>Explicatie at the moment the desktop copies it to the account (#Customers/#Suppliers), before #Dubluri.</summary>
    public string ExplicatieForAccount { get; set; } = "";
}

public sealed record PartnerResult(IReadOnlyList<PartnerRow> Rows, IReadOnlyList<PartnerRow> Totals, IReadOnlyCollection<string> AccountsWithMissingPartner);

/// <summary>Customers / Suppliers from desktop saft_import_prelucrare.prg (Parteneri, Journal problems, flags)
/// and saft_import_calcule.prg (rulaje, FCD/FCC, PCD/PCC, DCD/DCC, CustomersTotals/SuppliersTotals).</summary>
public static class PartnerCalculation
{
    public static PartnerResult Compute(bool customers, IReadOnlyList<PartyInput> parties, IReadOnlySet<string> partnerAccountsOfThisKind,
        IReadOnlySet<string> partnerAccountsOfOtherKindOnly, IReadOnlyList<GlPartnerMovement> gl, IReadOnlyList<PartnerAmounts> invoices,
        IReadOnlyList<PartnerAmounts> payments, IReadOnlySet<string> glaAccounts, IReadOnlyDictionary<string, (string Description, string StandardId)> accountInfo)
    {
        string Party(GlPartnerMovement m) => ((customers ? m.CustomerId : m.SupplierId) ?? "").Trim();
        var rows = parties.Select(p => new PartnerRow
        {
            AccountId = p.AccountId.Trim(), PartyId = p.PartyId.Trim(), Denumire = (p.Name ?? "").Trim(),
            RegistrationNumber = (p.RegistrationNumber ?? "").Trim(), Sid = p.Sid, Sic = p.Sic, Sfd = p.Sfd, Sfc = p.Sfc,
        }).ToList();
        var keys = rows.Select(r => (r.AccountId, r.PartyId)).ToHashSet();

        // Journal: GL lines on accounts whose FC is this kind (suppliers override customers) without a matching partner.
        foreach (var m in gl.Where(m => partnerAccountsOfThisKind.Contains(m.AccountId.Trim())))
        {
            var key = (m.AccountId.Trim(), Party(m));
            if (keys.Add(key)) rows.Add(new PartnerRow { AccountId = key.Item1, PartyId = key.Item2, RegistrationNumber = key.Item2, Missing = true });
        }

        var rul = gl.GroupBy(m => (m.AccountId.Trim(), Party(m))).ToDictionary(g => g.Key, g => (g.Sum(x => x.Rcd), g.Sum(x => x.Rcc)));
        var inv = invoices.GroupBy(x => (x.AccountId.Trim(), x.PartyId.Trim())).ToDictionary(g => g.Key, g => (g.Sum(x => x.Debit), g.Sum(x => x.Credit)));
        var pay = payments.GroupBy(x => (x.AccountId.Trim(), x.PartyId.Trim())).ToDictionary(g => g.Key, g => (g.Sum(x => x.Debit), g.Sum(x => x.Credit)));
        foreach (var r in rows)
        {
            var k = (r.AccountId, r.PartyId);
            if (rul.TryGetValue(k, out var a)) { r.Rcd = a.Item1; r.Rcc = a.Item2; }
            if (inv.TryGetValue(k, out var f)) { r.Fcd = f.Item1; r.Fcc = f.Item2; }
            // Suppliers: PCD = payments with indicator C; customers: PCC = indicator D.
            if (pay.TryGetValue(k, out var p)) { if (customers) r.Pcc = p.Item2; else r.Pcd = p.Item1; }
            r.AccountType = PlanCont.AccountType(r.AccountId);
            var d = (r.Sid - r.Sic) + (r.Rcd - r.Rcc) - (r.Sfd - r.Sfc);
            var c = (r.Sic - r.Sid) + (r.Rcc - r.Rcd) - (r.Sfc - r.Sfd);
            if (r.AccountType == "Activ") r.Dcd = d;
            if (r.AccountType == "Pasiv") r.Dcc = c;
            if (r.AccountType == "Bifunctional") { if (d > 0) r.Dcd = d; if (c > 0) r.Dcc = c; }
            var clasa8 = string.CompareOrdinal(r.AccountId, "8") >= 0;
            if (clasa8) { r.Dcd = 0; r.Dcc = 0; if (r.Rcd != 0 || r.Rcc != 0) r.Explicatie += "#Clasa8"; }
            if (r.Dcd != 0) r.Explicatie += "#DCD";
            if (r.Dcc != 0) r.Explicatie += "#DCC";
            if (r.Missing) r.Explicatie += customers ? "#Customer" : "#Supplier";
            r.LipsaCont = !glaAccounts.Contains(r.AccountId);
            if (r.LipsaCont) r.Explicatie += "#Cont";
            r.ExplicatieForAccount = r.Explicatie;
            if (accountInfo.TryGetValue(r.AccountId, out var info)) r.StandardId = info.StandardId;
        }
        foreach (var dup in rows.GroupBy(r => (r.AccountId, r.PartyId)).Where(g => g.Count() > 1).SelectMany(g => g))
            dup.Explicatie += "#Dubluri";

        var totals = rows.GroupBy(r => r.AccountId).Select(g =>
        {
            var t = new PartnerRow
            {
                AccountId = g.Key, Sid = g.Sum(r => r.Sid), Sic = g.Sum(r => r.Sic), Rcd = g.Sum(r => r.Rcd), Rcc = g.Sum(r => r.Rcc),
                Sfd = g.Sum(r => r.Sfd), Sfc = g.Sum(r => r.Sfc), Ncd = g.Sum(r => r.Ncd), Ncc = g.Sum(r => r.Ncc), Pcd = g.Sum(r => r.Pcd),
                Pcc = g.Sum(r => r.Pcc), Fcd = g.Sum(r => r.Fcd), Fcc = g.Sum(r => r.Fcc), Dcd = g.Sum(r => r.Dcd), Dcc = g.Sum(r => r.Dcc),
            };
            if (t.Dcd != 0) t.Explicatie += "#DCD";
            if (t.Dcc != 0) t.Explicatie += "#DCC";
            if (accountInfo.TryGetValue(t.AccountId, out var info)) { t.Denumire = info.Description; t.StandardId = info.StandardId; }
            return t;
        }).OrderBy(t => t.AccountId, StringComparer.Ordinal).ToList();

        return new(rows.OrderBy(r => r.AccountId, StringComparer.Ordinal).ThenBy(r => r.PartyId, StringComparer.Ordinal).ToList(), totals,
            rows.Where(r => r.Missing).Select(r => r.AccountId).ToHashSet(StringComparer.Ordinal));
    }
}
