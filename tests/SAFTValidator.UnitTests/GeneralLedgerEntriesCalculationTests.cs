using SAFTValidator.Application.Declarations;

public class GeneralLedgerEntriesCalculationTests
{
    private static readonly GlePartners NoPartners = new(new Dictionary<string, string>(), new Dictionary<string, string>(),
        new HashSet<(string, string)>(), new HashSet<(string, string)>(), new HashSet<(string, string)>(), new HashSet<(string, string)>());

    private static GleTransactionInput Tx(long n, string id, string cust = "009602646") =>
        new(n, id, "", 9, 2026, new(2026, 9, 1), new(2026, 9, 1), new(2026, 9, 1), cust, cust);

    [Fact]
    public void Line_from_desktop_screenshot_matches()
    {
        // GLE1.png: 851474, account 41111369, D 466.00 RON, TaxInformation 000/000000 without base or amount.
        var r = GeneralLedgerEntriesCalculation.Compute(
            [Tx(49, "851474 - Iesiri - 467614-Nr.0061010")],
            [new(1, 49, "851474 - Iesiri", "851474", "41111369", "0039405921", "0039405921", "Iesire DAY VETPET SRL", 466m, 0, "RON", 466m, 1m)],
            [new(1, "000", "000000", null, 0, 0)], new(5102, 49841092.56m, 49841092.56m), "RON", new HashSet<string> { "41111369" },
            NoPartners with { CustomerNames = new Dictionary<string, string> { ["009602646"] = "SIEMSGLUSS IBERICA S.A. - CN" } }, VatReference.Desktop);

        var t = Assert.Single(r.Transactions);
        Assert.Equal(("SIEMSGLUSS IBERICA S.A. - CN", "9 - 2026", ""), (t.Denumire, t.Period, t.Explicatie));
        var line = Assert.Single(t.Lines);
        Assert.Equal(("D", 466m, 0m, 0m, ""), (line.Dc, line.Amount, line.TaxBase, line.TaxAmount, line.Explicatie));
        var tax = Assert.Single(line.Taxes);
        Assert.Equal(("41111369", "D", 466m, 0m, 0m, 0m, 0m), (tax.AccountId, tax.Dc, tax.Amount, tax.TaxBase, tax.TaxBase2, tax.TaxAmount2, tax.TaxBaseD));
        Assert.Equal("#Curs#VAc#Curs#VAc", tax.Explicatie);
        Assert.StartsWith("Cod utilizat doar in cazurile p", tax.Description);
        Assert.Equal(new GleXmlTotals(1, 466m, 0m), r.Calculated);
    }

    [Fact]
    public void Vat_differences_and_currency_flags_reach_the_transaction()
    {
        var r = GeneralLedgerEntriesCalculation.Compute(
            [Tx(1, "T1")],
            [
                new(1, 1, "T1", "1", "4426", "", "", "TVA", 190m, 0, "RON", 190m, 1m),
                new(2, 1, "T1", "2", "401", "", "", "EUR", 0, 100m, "EUR", 0m, 0m),
                new(3, 1, "T1", "3", "8035", "", "", "x", 5m, 0, "RON", 5m, 1m),
            ],
            [new(1, "300", "301101", 19m, 1000m, 180m)], null, "RON", new HashSet<string> { "4426", "401" }, NoPartners, VatReference.Desktop);

        var t = Assert.Single(r.Transactions);
        var vat = t.Lines[0];
        Assert.Equal((1000m, 190m, 180m, -10m), (vat.Taxes[0].TaxBase2, vat.Taxes[0].TaxAmount2, vat.TaxAmount, vat.Taxes[0].TaxAmountD));
        Assert.Equal(("#TVA", true, 190m), (vat.Explicatie, vat.ProblemaTva, vat.TaxBase));
        Assert.Equal("#Curs#VAc#Curs#VAc", t.Lines[1].Explicatie);
        Assert.Equal("#Cont#Clasa8", t.Lines[2].Explicatie);
        // Two Moneda_Post passes: line flags once, then the doubled line flags, then the transaction flags.
        Assert.Equal("#Curs#VAc#Curs#VAc#Curs#VAc#Cont#Clasa8#TVA", t.Explicatie);
        Assert.True(t.ProblemaTva);
        Assert.Equal(new GleXmlTotals(3, 195m, 100m), r.Calculated);
    }

    [Fact]
    public void Missing_and_duplicate_partners_are_flagged_on_lines()
    {
        var partners = NoPartners with
        {
            MissingCustomers = new HashSet<(string, string)> { ("4111", "C9") },
            DuplicateSuppliers = new HashSet<(string, string)> { ("401", "S1") },
        };
        var r = GeneralLedgerEntriesCalculation.Compute([Tx(1, "T1")],
            [new(1, 1, "T1", "1", "4111", "C9", "", "x", 10m, 0, "RON", 10m, 1m), new(2, 1, "T1", "2", "401", "", "S1", "x", 0, 10m, "RON", 10m, 1m)],
            [], null, "RON", new HashSet<string> { "4111", "401" }, partners, VatReference.Desktop);
        Assert.Equal(new[] { "#Customer", "#Dubluri" }, r.Transactions[0].Lines.Select(l => l.Explicatie));
        Assert.Equal("#Customer", r.Transactions[0].Explicatie);
    }
}

public class GleDiscountAndDeclarationTests
{
    [Fact]
    public void Discount_on_767_matches_desktop_screenshot()
    {
        // GL_Entries_Lines_Tax.png: 853439, account 767, C 50.49 RON, 21% without TaxBase, TaxAmount -10.60.
        // The screenshot uses 301104, missing from the archived safttva.dbf (2023); 301101 has the same tTVA/flags.
        var none = new HashSet<(string, string)>();
        var r = GeneralLedgerEntriesCalculation.Compute(
            [new(2232, "853439 - Intrari", "", 9, 2026, null, null, null, "009602646", "009602646")],
            [new(1, 2232, "853439 - Intrari", "853439", "767", "00447220", "00447220", "Discount BIRO-MEDIA", 0, 50.49m, "RON", 50.49m, 1m)],
            [new(1, "300", "301101", 21m, 0, -10.60m)], null, "RON", new HashSet<string> { "767" },
            new(new Dictionary<string, string>(), new Dictionary<string, string>(), none, none, none, none), VatReference.Desktop);

        var line = r.Transactions[0].Lines[0];
        Assert.Equal(("C", 50.49m, 50.49m, -10.60m, "#TVA"), (line.Dc, line.Amount, line.TaxBase, line.TaxAmount, line.Explicatie));
        var tax = line.Taxes[0];
        Assert.Equal((-50.49m, -50.49m, -10.60m, 50.49m, 10.60m, -50.49m, -21.20m),
            (tax.Amount, tax.TaxBase, tax.TaxAmount, tax.TaxBase2, tax.TaxAmount2, tax.TaxBaseD, tax.TaxAmountD));
        Assert.StartsWith("#Curs#VaC", tax.Explicatie);
        Assert.Equal("#TVA", r.Transactions[0].Explicatie);
    }

    [Theory]
    [InlineData("<declaratieUnica luna_r=\"9\" an_r=\"2026\"><angajator cif=\"9602646\"/><angajatorA A_codOblig=\"602\"/><angajatorA A_codOblig=\"412\"/></declaratieUnica>", "D112", "9602646", 2)]
    [InlineData("<declaratie100 luna=\"9\" an=\"2026\" cui=\"9602646\"><obligatie cod_oblig=\"1\"/></declaratie100>", "D100", "9602646", 1)]
    [InlineData("<declaratie207 luna=\"12\" an=\"2025\" cui=\"9602646\"><benef/><benef/><benef/></declaratie207>", "D207", "9602646", 3)]
    public void Other_declarations_are_recognised(string xml, string kind, string cui, int records)
    {
        var doc = DeclarationXml.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml)));
        var h = DeclarationXml.Header(doc);
        Assert.Equal((kind, cui), (h.Kind, h.Cui));
        Assert.NotEqual("", h.Luna);
        Assert.Equal(records, DeclarationXml.RecordCount(doc, kind));
    }
}
