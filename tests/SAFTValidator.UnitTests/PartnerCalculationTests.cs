using SAFTValidator.Application.Declarations;

public class PartnerCalculationTests
{
    private static readonly Dictionary<string, (string, string)> Info = new() { ["4111912"] = ("CMVI DR.DUMA VLAD", "411.912") };
    private static readonly HashSet<string> Gla = ["4111912", "4111001"];

    private static PartnerResult Run(PartyInput[] parties, GlPartnerMovement[] gl, PartnerAmounts[]? inv = null, PartnerAmounts[]? pay = null) =>
        PartnerCalculation.Compute(true, parties, parties.Select(p => p.AccountId).ToHashSet(), new HashSet<string>(), gl, inv ?? [], pay ?? [], Gla, Info);

    [Fact]
    public void Customer_from_desktop_screenshot_has_no_differences()
    {
        var r = Run([new("4111912", "C1", "CMVI DR.DUMA VLAD", "RO1", 0, 0, 0, 0)],
            [new("4111912", "C1", null, 3817.74m, 3817.74m)], [new("4111912", "C1", 3817.74m, 0)], [new("4111912", "C1", 0, 3817.74m)]);
        var c = Assert.Single(r.Rows);
        Assert.Equal((3817.74m, 3817.74m, 3817.74m, 0m, 3817.74m, 0m, 0m, "", "Activ"), (c.Rcd, c.Rcc, c.Fcd, c.Fcc, c.Pcc, c.Pcd, c.Dcd, c.Explicatie, c.AccountType));
        var t = Assert.Single(r.Totals);
        Assert.Equal(("CMVI DR.DUMA VLAD", "411.912", 3817.74m), (t.Denumire, t.StandardId, t.Rcd));
    }

    [Fact]
    public void Missing_customers_duplicates_and_differences_are_flagged()
    {
        var r = Run([new("4111001", "A", "X", "", 100, 0, 150, 0), new("4111001", "A", "X", "", 0, 0, 0, 0)],
            [new("4111001", "A", null, 10, 0), new("4111001", "B", null, 5, 0)]);
        Assert.All(r.Rows.Where(x => x.PartyId == "A"), x => Assert.EndsWith("#Dubluri", x.Explicatie));
        Assert.StartsWith("#DCD", r.Rows.First(x => x.PartyId == "A" && x.Sid == 100).Explicatie); // 100 + 10 - 150 = -40
        var missing = r.Rows.Single(x => x.PartyId == "B");
        Assert.Equal(("#DCD#Customer", 5m), (missing.Explicatie, missing.Rcd));
        Assert.Contains("4111001", r.AccountsWithMissingPartner);
        Assert.Equal("#DCD", Assert.Single(r.Totals).Explicatie);
    }

    [Fact]
    public void Gla_gets_partner_flags_in_desktop_order()
    {
        var flags = new PartnerAccountFlags(new HashSet<string> { "4111" }, new HashSet<string>(), new HashSet<string> { "4111" }, new HashSet<string>());
        var rows = GeneralLedgerAccountsCalculation.Compute([new("4111", "Clienti", "4111", "Activ", 0, 0, 0, 0)],
            new Dictionary<string, AccountMovements>(), [], partners: flags);
        Assert.Equal("#Analitice#Customer#Customers", rows.Single(r => r.AccountId == "4111").Explicatie);
    }
}
