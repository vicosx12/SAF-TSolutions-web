using System.Text;
using SAFTValidator.Application.Declarations;

public class InvoiceCorrelationTests
{
    private static readonly DeclarationHeader H394 = new("D394", "6472592", "08", "2026");
    private static readonly DeclarationHeader H390 = new("D390", "6472592", "08", "2026");

    private static D394Op1 Op(string tip, string tp, decimal cota, string cod, decimal baza, decimal tva, string den = "X") =>
        new(tip, tp, cota, cod, den, 1, baza, tva, "", "", "1");

    private static InvoiceLineInput Sale(string party, string code, decimal amount, decimal tax, string name = "X") =>
        new(false, party, name, code, null, amount, tax, "4111");
    private static InvoiceLineInput Buy(string party, string code, decimal amount, decimal tax, string account = "371", string name = "X") =>
        new(true, party, name, code, null, amount, tax, account);

    private static InvoiceCorrelationResult Run(IReadOnlyList<D394Op1> ops, IReadOnlyList<D390Operatie> eu, params InvoiceLineInput[] lines) =>
        InvoiceCorrelation.Compute(ops.Count > 0 ? H394 : null, ops, eu.Count > 0 ? H390 : null, eu, lines, VatReference.Desktop);

    [Fact]
    public void Parses_op1_and_operatie()
    {
        var xml = "<declaratie394 xmlns=\"mfp:anaf:dgti:d394:declaratie:v4\" luna=\"8\" an=\"2026\" cui=\"6472592\">" +
                  "<op1 tip=\"L\" tip_partener=\"1\" cota=\"19\" cuiP=\"123\" denP=\"ABC\" nrFact=\"2\" baza=\"100\" tva=\"19\"><op11 nrFactPR=\"1\"/></op1></declaratie394>";
        var doc = DeclarationXml.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml)));
        Assert.Equal(new DeclarationHeader("D394", "6472592", "08", "2026"), DeclarationXml.Header(doc));
        var op = Assert.Single(DeclarationXml.D394(doc));
        Assert.Equal(("L", "1", 19m, "123", "ABC", 2L, 100m, 19m), (op.Tip, op.TipPartener, op.Cota, op.Cod, op.Denumire, op.NrFact, op.Baza, op.Tva));
        var d390 = DeclarationXml.Load(new MemoryStream(Encoding.UTF8.GetBytes("<declaratie390 luna=\"8\" an=\"2026\" cui=\"1\"><operatie tip=\"L\" tara=\"DE\" codO=\"999\" denO=\"GmbH\" baza=\"50\"/></declaratie390>")));
        Assert.Equal(new D390Operatie("L", "DE", "999", "GmbH", 50m), Assert.Single(DeclarationXml.D390(d390)));
    }

    [Fact]
    public void Domestic_sale_matches_d394_by_key_and_rounds()
    {
        var r = Run([Op("L", "1", 19, "4221306", 100, 19)], [], Sale("004221306", "310309", 60.4m, 11.4m), Sale("004221306", "310309", 40m, 7.6m));
        var row = Assert.Single(r.D394);
        Assert.Equal((100m, 19m, 0m, 0m, "", "004221306", "CUI"), (row.Baza2, row.Tva2, row.BazaD, row.TvaD, row.Explicatie, row.Analitic, row.Cuit));
    }

    [Fact]
    public void Unmatched_purchase_is_added_from_saft_with_differences()
    {
        var r = Run([Op("A", "1", 19, "555", 10, 2)], [], Buy("00777", "301101", 200, 38, name: "Furnizor"));
        Assert.Equal("#Baza#TVA", r.D394[0].Explicatie);
        var added = r.D394[1];
        Assert.Equal(("A", "1", 19m, "777", 200m, 38m, true, "Furnizor"), (added.Tip, added.TipPartener, added.Cota, added.Cod, added.Baza2, added.Tva2, added.Saft, added.Denumire));
        Assert.Equal("#Baza#TVA", added.Explicatie);
    }

    [Fact]
    public void Purchase_types_follow_desktop_rules()
    {
        var r = Run([], [],
            Buy("00100", "310335", 100, 19),          // tIncasare -> AI
            Buy("00200", "310312", 100, 0),           // cota 0 -> tip_partener 2 -> N
            Buy("02CN9", "301101", 100, 19));         // import -> X
        Assert.Equal(new[] { ("AI", "1"), ("N", "2"), ("X", "1") }, r.D394.Select(x => (x.Tip, x.TipPartener)).OrderBy(x => x.Tip));
        Assert.All(r.D394, x => Assert.Equal("", x.Explicatie));
    }

    [Fact]
    public void Eu_operations_match_d390_directly_or_through_swapped_prefix()
    {
        var r = Run([], [new("L", "DE", "111", "A", 100), new("P", "FR", "222", "B", 50)],
            Sale("01DE111", "310303", 100, 0),
            Sale("05FR222", "310305", 49, 0));
        Assert.DoesNotContain(r.D394, x => x.Analitic == "01DE111");
        Assert.Equal((100m, 0m, ""), (r.D390[0].Baza2, r.D390[0].BazaD, r.D390[0].Explicatie));
        Assert.Equal((0m, 50m, "#Baza"), (r.D390[1].Baza2, r.D390[1].BazaD, r.D390[1].Explicatie));
    }

    [Fact]
    public void Zero_rated_domestic_cui_sales_are_not_added()
    {
        var r = Run([], [], Sale("004221306", "310312", 100, 0));
        Assert.Empty(r.D394);
    }

    [Fact]
    public void Cnp_cui_type_by_length()
    {
        Assert.Equal("CNP", InvoiceCorrelation.CnpCuiType("1960523460024"));
        Assert.Equal("", InvoiceCorrelation.CnpCuiType("1960523460025"));
        Assert.Equal("CUI", InvoiceCorrelation.CnpCuiType("4221306"));   // MFP, example from desktop __customerid
        Assert.Equal("CUI", InvoiceCorrelation.CnpCuiType(" 6472592 "));
        Assert.Equal("", InvoiceCorrelation.CnpCuiType("4221307"));
        Assert.Equal("", InvoiceCorrelation.CnpCuiType("DE123"));
        Assert.Equal("", InvoiceCorrelation.CnpCuiType(""));
        Assert.Equal("CUI", InvoiceCorrelation.CnpCuiType("4221306*12"));  // text after "*" ignored
        Assert.Equal("", InvoiceCorrelation.CnpCuiType("04221306"));       // leading zero rejected
        Assert.Equal("", InvoiceCorrelation.CnpCuiType("12345678901"));    // more than 10 digits
        Assert.Equal("", InvoiceCorrelation.CnpCuiType("0960523460024"));  // CNP starting with 0
    }
}
