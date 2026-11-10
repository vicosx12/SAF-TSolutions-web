using SAFTValidator.Application.Declarations;

public class TaxTableCalculationTests
{
    private static readonly DateOnly Today = new(2026, 11, 5);

    [Fact]
    public void Totals_group_by_ttva_and_flag_missing_tax_types()
    {
        var codes = new[]
        {
            new TaxCodeInput(1, "300", "301101", "x", 21, 1),
            new TaxCodeInput(2, "300", "301301", "x", 21, 1),
            new TaxCodeInput(3, "300", "310309", "x", 21, 1),
        };
        var lines = new[]
        {
            new GlTaxLine("300", "301101", "D", 1000, 210), new GlTaxLine("300", "301101", "C", 50.49m, 10.60m),
            new GlTaxLine("300", "301301", "D", 100, 21),
            new GlTaxLine("300", "310309", "C", 2000, 420),
            new GlTaxLine("000", "000000", "D", 5, 0),
        };
        var r = TaxTableCalculation.Compute(codes, lines, Today, VatReference.Desktop);

        var missing = r.Totals[0];
        Assert.Equal(("000", "", "#Tax", 0m), (missing.TaxType, missing.TTva, missing.Explicatie, missing.BaseRate));
        // Current desktop safttva maps the 19% codes to the 2025 D300 rows 24.1 / 09.1.
        var t24 = r.Totals.Single(t => t.TTva == "24.1" && !t.Tvai);
        Assert.Equal((1000m, 50.49m, 949.51m, 0m, 210m, 10.60m), (t24.Rcd, t24.Rcc, t24.Sfd, t24.Sfc, t24.Rcdt, t24.Rcct));
        Assert.StartsWith("Achizitii de bunuri si servicii taxabile", t24.Description);
        Assert.True(r.Totals.Single(t => t.TTva == "24.1" && t.Tvai).Rcd == 100);
        var t09 = r.Totals.Single(t => t.TTva == "09.1");
        Assert.Equal((2000m, 2000m, 420m), (t09.Rcc, t09.Sfc, t09.Rcct));

        var detail000 = r.Detail.Single(d => d.TaxType == "000");
        Assert.True(detail000.Lipsa);
        Assert.StartsWith("Cod utilizat doar", detail000.Description);
    }

    [Fact]
    public void Reverse_charge_codes_add_debit_base_to_rcdt()
    {
        var r = TaxTableCalculation.Compute([new TaxCodeInput(1, "300", "301201", "x", 21, 1)],
            [new GlTaxLine("300", "301201", "D", 100, 21)], Today, VatReference.Desktop);
        Assert.Equal(121m, r.Detail[0].Rcdt);
    }
}
