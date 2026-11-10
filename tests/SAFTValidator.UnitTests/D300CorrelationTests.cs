using System.Text;
using SAFTValidator.Application.Declarations;

public class D300CorrelationTests
{
    private static readonly DateOnly Period = new(2026, 8, 1);

    private static D300Declaration Decl(string attributes) =>
        D300Declaration.Parse(new MemoryStream(Encoding.UTF8.GetBytes(
            $"<declaratie300 xmlns=\"mfp:anaf:dgti:d300:declaratie:v9\" luna=\"8\" an=\"2026\" cui=\"6472592\" tip_decont=\"L\" pro_rata=\"0\" {attributes}/>")));

    private static D300Row Row(IReadOnlyList<D300Row> rows, string tTva) => rows.Single(r => r.TTva == tTva);

    private static IReadOnlyList<D300Row> Compute(D300Declaration? d, params GlTaxRow[] tax) =>
        D300Correlation.Compute(d, Period, tax, [], VatReference.Desktop);

    [Fact]
    public void Parses_root_attributes_like_d300x()
    {
        var d = Decl("R9_1=\"1000\" R9_2=\"190\"");
        Assert.Equal(("6472592", "08", "2026", "L"), (d.Cui, d.Luna, d.An, d.TipDecont));
        Assert.Equal(1000m, d["R9_1"]);
        Assert.Equal(0m, d["R10_1"]);
        Assert.Throws<InvalidDataException>(() => D300Declaration.Parse(new MemoryStream(Encoding.UTF8.GetBytes("<declaratie394 />"))));
    }

    [Fact]
    public void Matching_sales_vat_has_no_explanation()
    {
        var rows = Compute(Decl("R9_1=\"1000\" R9_2=\"190\""), new GlTaxRow("310309", 19, "4427", "C", 190, 1000, 190));
        var r = Row(rows, "09");
        Assert.Equal((1000m, 190m, 1000m, 190m, 0m, 0m, ""), (r.Baza, r.Tva, r.Baza2, r.Tva2, r.BazaD, r.TvaD, r.Explicatie));
        Assert.Equal("V", r.Grupa);
        Assert.Equal(("6472592", "08"), (r.Cui, r.Luna));
    }

    [Fact]
    public void Differences_are_flagged_and_incasare_codes_ignored()
    {
        var rows = Compute(Decl("R22_1=\"600\" R22_2=\"100\""),
            new GlTaxRow("301101", 19, "4426", "D", 95, 500, 95),
            new GlTaxRow("301301", 19, "4426", "D", 19, 100, 19));
        var r = Row(rows, "24");
        Assert.Equal((500m, 95m, 100m, 5m, "#Baza#TVA"), (r.Baza2, r.Tva2, r.BazaD, r.TvaD, r.Explicatie));
    }

    [Fact]
    public void Sub_rows_roll_up_then_parent_reference_rows_copy()
    {
        var rows = Compute(null, new GlTaxRow("300201", 19, "4426", "D", 19, 100, 19), new GlTaxRow("300101", 19, "4426", "D", 38, 200, 38));
        Assert.Equal((100m, 19m), (Row(rows, "05.1").Baza2, Row(rows, "05.1").Tva2));
        Assert.Equal((300m, 57m), (Row(rows, "05").Baza2, Row(rows, "05").Tva2));
        Assert.Equal((300m, 57m), (Row(rows, "20").Baza2, Row(rows, "20").Tva2));
        Assert.Equal((100m, 19m), (Row(rows, "20.1").Baza2, Row(rows, "20.1").Tva2));
        Assert.All(rows, r => Assert.Equal("", r.Explicatie));
    }

    [Fact]
    public void Account_4428_without_tax_amount_derives_base_from_rate()
    {
        var rows = Compute(null, new GlTaxRow("300101", null, "4428.01", "C", 19, null, null));
        Assert.Equal((100m, 19m), (Row(rows, "05").Baza2, Row(rows, "05").Tva2));
    }

    [Fact]
    public void Discounts_on_609_flip_base_sign()
    {
        var rows = Compute(null, new GlTaxRow("301101", 19, "609", "C", 100, 100, -19));
        Assert.Equal((-100m, -19m), (Row(rows, "24").Baza2, Row(rows, "24").Tva2));
    }

    [Fact]
    public void Opening_balance_4424_fills_row_42_and_formula_rows_skip_differences()
    {
        var rows = D300Correlation.Compute(Decl("R38_2=\"500\" R17_2=\"7\""), new DateOnly(2025, 7, 1), [], // rows 42/43 from 4424/4423 exist only on the pre-August-2025 form
            [new GlAccountBalance("4424", 500.4m, 0)], VatReference.Desktop);
        Assert.Equal(500m, Row(rows, "42").Tva2);
        Assert.Equal("", Row(rows, "42").Explicatie);
        var formula = Row(rows, "19");
        Assert.True(formula.EFormula);
        Assert.Equal((0m, ""), (formula.TvaD, formula.Explicatie));
    }

    [Fact]
    public void Rows_are_ordered_like_the_desktop_ttva_index()
    {
        var order = Compute(null).Select(r => r.TTva).ToList();
        Assert.True(order.IndexOf("03") < order.IndexOf("03.1") && order.IndexOf("03.1") < order.IndexOf("04"));
        Assert.Equal("A", order[^2]);
        Assert.DoesNotContain(Compute(null), r => r.Saft);
    }
}
