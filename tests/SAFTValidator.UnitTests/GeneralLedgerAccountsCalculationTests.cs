using SAFTValidator.Application.Declarations;

public class GeneralLedgerAccountsCalculationTests
{
    private static AccountInput A(string id, string std, string desc, string type, decimal sid = 0, decimal sic = 0, decimal sfd = 0, decimal sfc = 0) =>
        new(id, desc, std, type, sid, sic, sfd, sfc);
    private static AccountMovements Rd(decimal rcd, decimal rcc = 0) => new(rcd, rcc, 0, 0, 0, 0);

    // Values from the desktop screenshot (account 105 and its analytics).
    private static readonly AccountInput[] Accounts =
    [
        A("105", "105", "Rezerve din reevaluare", "Pasiv", sic: 113506.68m, sfc: 102155.99m),
        A("10501", "105.01", "SEDIUL PRINCIPAL - C1", "Pasiv", sic: 34716.68m, sfc: 31245.02m),
        A("10507", "105.07", "DEPOZIT MEDICAMENTE", "Pasiv", sic: 5679.21m, sfc: 5111.29m),
        A("10508", "105.08", "HOL LEGATURA", "Pasiv", sic: 2893.26m, sfc: 2603.93m),
        A("10509", "105.09", "SECTIE INJECTABILE", "Pasiv", sic: 5404.25m, sfc: 4863.83m),
        A("10510", "105.10", "SEDIU BUCURESTI", "Pasiv", sic: 52324.46m, sfc: 47091.98m),
        A("10513", "105.13", "reevaluare alei asfaltate", "Pasiv", sic: 12488.82m, sfc: 11239.94m),
        A("1012", "1012", "x", "Pasiv", sic: 1000000m, sfc: 1000000m),
        A("101", "101", "Capital", "Pasiv", sic: 1000000m, sfc: 1000000m),
    ];
    private static readonly Dictionary<string, AccountMovements> Moves = new()
    {
        ["10501"] = Rd(3471.66m), ["10507"] = Rd(567.92m), ["10508"] = Rd(289.33m), ["10509"] = Rd(540.42m), ["10510"] = Rd(5232.48m), ["10513"] = Rd(1248.88m),
    };

    [Fact]
    public void Synthetic_accounts_roll_up_children_like_desktop()
    {
        var rows = GeneralLedgerAccountsCalculation.Compute(Accounts, Moves, []);
        var r105 = rows.Single(r => r.AccountId == "105");
        Assert.True(r105.ESintetic);
        Assert.Equal((0m, 113506.68m, 11350.69m, 0m, 0m, 102155.99m), (r105.Sid, r105.Sic, r105.Rcd, r105.Rcc, r105.Sfd, r105.Sfc));
        Assert.Equal("", r105.Explicatie);
        Assert.Equal("Rezerve din reevaluare", r105.Denumire);
        var a = rows.Single(r => r.AccountId == "10501");
        Assert.False(a.ESintetic);
        Assert.Equal(("SEDIUL PRINCIPAL - C1", "105.01", 3471.66m), (a.Denumire, a.StandardId, a.Rcd));
        // 1012 is analytic in PlanCont: keeps the plan description, no difference check.
        var a1012 = rows.Single(r => r.AccountId == "1012");
        Assert.Equal(("Capital subscris varsat", true), (a1012.Denumire, a1012.EAnalitic));
        Assert.Equal(new[] { "101", "1012", "105", "10501" }, rows.Take(4).Select(r => r.AccountId));
    }

    [Fact]
    public void Header_totals_use_synthetic_rows_per_class()
    {
        var rows = GeneralLedgerAccountsCalculation.Compute(Accounts, Moves, []);
        var t = GeneralLedgerAccountsCalculation.Totals(rows, 0);
        Assert.Equal((1113506.68m, 11350.69m, 1102155.99m), (t.Sic, t.Rcd, t.Sfc));
        Assert.Equal(0m, GeneralLedgerAccountsCalculation.Totals(rows, 8).Sic);
    }

    [Fact]
    public void Differences_class8_and_missing_accounts_are_flagged()
    {
        var rows = GeneralLedgerAccountsCalculation.Compute(
            [A("51219", "5121.9", "Banca", "Activ", sid: 100, sfd: 150), A("8035", "8035", "x", "Activ")],
            new Dictionary<string, AccountMovements> { ["51219"] = Rd(60), ["8035"] = Rd(5), ["4111"] = Rd(1) }, ["4111"]);
        var bank = rows.Single(r => r.AccountId == "51219");
        Assert.Equal((10m, "#DCD"), (bank.Dcd, bank.Explicatie));
        Assert.Equal((0m, "#Clasa8"), (rows.Single(r => r.AccountId == "8035").Dcd, rows.Single(r => r.AccountId == "8035").Explicatie));
        var missing = rows.Single(r => r.AccountId == "4111");
        Assert.Equal(("#Cont", "Activ", 1m), (missing.Explicatie, missing.AccountType, missing.Rcd));
        // Synthetic 512 is created from its analytics (#Sintetice3).
        var s512 = rows.Single(r => r.AccountId == "512");
        Assert.Equal(("#Sintetice3", 100m, 60m, 150m, true), (s512.StandardId, s512.Sid, s512.Rcd, s512.Sfd, s512.ESintetic));
    }

    [Fact]
    public void GetSold_matches_desktop()
    {
        Assert.Equal(5m, GeneralLedgerAccountsCalculation.GetSold("Activ", "SID", 10, 5));
        Assert.Equal(0m, GeneralLedgerAccountsCalculation.GetSold("Pasiv", "SID", 10, 5));
        Assert.Equal(0m, GeneralLedgerAccountsCalculation.GetSold("Bifunctional", "SIC", 10, 5));
        Assert.Equal(0m, GeneralLedgerAccountsCalculation.GetSold("", "SID", 10, 5));
    }
}
