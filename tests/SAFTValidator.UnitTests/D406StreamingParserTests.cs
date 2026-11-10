using SAFTValidator.Application.D406;
using SAFTValidator.Domain.D406;
using SAFTValidator.Infrastructure.D406;

namespace SAFTValidator.UnitTests;

public class D406StreamingParserTests
{
    private const string Ns = "mfp:anaf:dgti:d406:declaratie:v1";

    [Fact]
    public async Task MissingNumericValuesRemainOptionalAndCompleteImport()
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><MasterFiles><GeneralLedgerAccounts><Account><AccountID>1</AccountID></Account></GeneralLedgerAccounts></MasterFiles></AuditFile>";

        var counts = await new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken);

        Assert.Equal(1, counts.Accounts);
        Assert.Equal(0m, sink.Account!.OpeningDebit);
        Assert.True(sink.Completed);
        Assert.False(sink.Failed);
    }

    [Fact]
    public async Task MalformedPresentNumericValueFailsAndRollsBack()
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><MasterFiles><GeneralLedgerAccounts><Account><AccountID>1</AccountID><OpeningDebitBalance>12x</OpeningDebitBalance></Account></GeneralLedgerAccounts></MasterFiles></AuditFile>";

        var error = await Assert.ThrowsAsync<FormatException>(() => new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken));

        Assert.Contains("OpeningDebitBalance", error.Message);
        Assert.True(sink.Failed);
        Assert.False(sink.Completed);
    }

    [Theory]
    [InlineData("1,234")]
    [InlineData("1e3")]
    [InlineData("(12)")]
    public async Task Decimal_values_with_non_xml_numeric_syntax_fail(string value)
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><MasterFiles><GeneralLedgerAccounts><Account><OpeningDebitBalance>{value}</OpeningDebitBalance></Account></GeneralLedgerAccounts></MasterFiles></AuditFile>";
        await Assert.ThrowsAsync<FormatException>(() => new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken));
        Assert.True(sink.Failed);
        Assert.False(sink.Completed);
    }

    [Fact]
    public async Task Signed_decimal_value_is_preserved()
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><MasterFiles><GeneralLedgerAccounts><Account><OpeningDebitBalance>-1234.50</OpeningDebitBalance></Account></GeneralLedgerAccounts></MasterFiles></AuditFile>";
        await new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken);
        Assert.Equal(-1234.50m, sink.Account!.OpeningDebit);
    }

    [Fact]
    public async Task Gl_transaction_tax_base_is_preserved()
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><GeneralLedgerEntries><Transaction><TransactionID>TX1</TransactionID><TransactionLine><RecordID>1</RecordID><TaxInformation><TaxType>VAT</TaxType><TaxCode>S</TaxCode><TaxBase>123.45</TaxBase><TaxAmount>23.45</TaxAmount></TaxInformation></TransactionLine></Transaction></GeneralLedgerEntries></AuditFile>";

        await new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken);

        Assert.Equal(123.45m, sink.TransactionLine!.TaxBase);
    }

    [Fact]
    public async Task Multiple_gl_tax_entries_preserve_all_nested_fields_and_order()
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><GeneralLedgerEntries><Transaction><TransactionID>TX1</TransactionID><TransactionLine><RecordID>1</RecordID><TaxInformation><TaxType>VAT</TaxType><TaxCode>STD</TaxCode><TaxPercentage>19</TaxPercentage><TaxBase>100</TaxBase><TaxBaseDescription>RON</TaxBaseDescription><TaxAmount><Amount>19</Amount><CurrencyCode>EUR</CurrencyCode><CurrencyAmount>3.8</CurrencyAmount><ExchangeRate>5</ExchangeRate></TaxAmount><TaxExemptionReason>reason</TaxExemptionReason><TaxDeclarationPeriod>2026-01</TaxDeclarationPeriod></TaxInformation><TaxInformation><TaxType>EXCISE</TaxType><TaxCode>FUEL</TaxCode><TaxAmount><Amount>7</Amount><CurrencyCode>RON</CurrencyCode><CurrencyAmount>7</CurrencyAmount></TaxAmount></TaxInformation></TransactionLine><TransactionLine><RecordID>2</RecordID><TaxInformation><TaxType>VAT</TaxType><TaxCode>RED</TaxCode><TaxAmount><Amount>1</Amount><CurrencyCode>RON</CurrencyCode><CurrencyAmount>1</CurrencyAmount></TaxAmount></TaxInformation></TransactionLine></Transaction></GeneralLedgerEntries></AuditFile>";
        await new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken);
        Assert.Equal(3, sink.TaxInformation.Count);
        var first=sink.TaxInformation[0]; Assert.Equal(1, first.SourceOrdinal); Assert.Equal(1, first.Ordinal); Assert.Equal("VAT", first.TaxType); Assert.Equal("STD", first.TaxCode); Assert.Equal(19m, first.TaxPercentage); Assert.Equal(100m, first.TaxBase); Assert.Equal("RON", first.TaxBaseDescription); Assert.Equal(19m, first.TaxAmount); Assert.Equal("EUR", first.TaxCurrencyCode); Assert.Equal(3.8m, first.TaxCurrencyAmount); Assert.Equal(5m, first.TaxExchangeRate); Assert.Equal("reason", first.TaxExemptionReason); Assert.Equal("2026-01", first.TaxDeclarationPeriod);
        Assert.Equal(2, sink.TaxInformation[1].SourceOrdinal); Assert.Equal(2, sink.TaxInformation[1].Ordinal); Assert.Equal("EXCISE", sink.TaxInformation[1].TaxType); Assert.Null(sink.TaxInformation[1].TaxPercentage); Assert.Null(sink.TaxInformation[1].TaxBase); Assert.Null(sink.TaxInformation[1].TaxExchangeRate); Assert.Equal(3, sink.TaxInformation[2].SourceOrdinal); Assert.Equal(1, sink.TaxInformation[2].Ordinal);
    }

    [Fact]
    public async Task Legacy_scalar_tax_amount_remains_compatible()
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><GeneralLedgerEntries><Transaction><TransactionID>TX1</TransactionID><TransactionLine><RecordID>1</RecordID><TaxInformation><TaxType>VAT</TaxType><TaxCode>S</TaxCode><TaxBase>123.45</TaxBase><TaxAmount>23.45</TaxAmount></TaxInformation></TransactionLine></Transaction></GeneralLedgerEntries></AuditFile>";
        await new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken);
        Assert.Equal(23.45m, sink.TransactionLine!.TaxAmount); Assert.Equal(23.45m, sink.TaxInformation.Single().TaxAmount);
    }

    [Theory]
    [InlineData("0.1234567", "TaxPercentage")]
    [InlineData("1234567890123", "TaxBase")]
    [InlineData("1.234", "TaxAmount.Amount")]
    [InlineData("2.1234567", "TaxAmount.ExchangeRate")]
    public async Task Tax_values_exceeding_database_precision_fail_instead_of_rounding(string value, string field)
    {
        var sink = new RecordingSink();
        var taxAmount = field == "TaxAmount.Amount" ? $"<TaxAmount><Amount>{value}</Amount><CurrencyCode>EUR</CurrencyCode><CurrencyAmount>1.00</CurrencyAmount></TaxAmount>" : "<TaxAmount><Amount>1.00</Amount><CurrencyCode>EUR</CurrencyCode><CurrencyAmount>1.00</CurrencyAmount><ExchangeRate>2.00</ExchangeRate></TaxAmount>";
        var taxValue = field is "TaxAmount.Amount" or "TaxAmount.ExchangeRate" ? "" : $"<{field}>{value}</{field}>";
        var exchangeRate = field == "TaxAmount.ExchangeRate" ? $"<ExchangeRate>{value}</ExchangeRate>" : "";
        taxAmount = taxAmount.Replace("<ExchangeRate>2.00</ExchangeRate>", exchangeRate);
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><GeneralLedgerEntries><Transaction><TransactionID>TX1</TransactionID><TransactionLine><RecordID>1</RecordID><TaxInformation><TaxType>VAT</TaxType><TaxCode>S</TaxCode>{taxValue}{taxAmount}</TaxInformation></TransactionLine></Transaction></GeneralLedgerEntries></AuditFile>";

        var error = await Assert.ThrowsAsync<FormatException>(() => new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken));

        Assert.Contains("precision", error.Message);
        Assert.True(sink.Failed);
    }

    [Theory]
    [InlineData("SalesInvoices")]
    [InlineData("PurchaseInvoices")]
    public async Task Invoice_line_reads_nested_amount_without_concatenating_currency(string section)
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><SourceDocuments><{section}><Invoice><InvoiceNo>I1</InvoiceNo><InvoiceLine><LineNumber>1</LineNumber><InvoiceLineAmount><Amount>1817.28</Amount><CurrencyCode>RON</CurrencyCode><CurrencyAmount>1817.28</CurrencyAmount><ExchangeRate>1</ExchangeRate></InvoiceLineAmount></InvoiceLine></Invoice></{section}></SourceDocuments></AuditFile>";
        await new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken);
        Assert.Equal(1817.28m, sink.InvoiceLine!.LineAmount);
    }

    [Fact]
    public async Task Payment_line_reads_nested_amount()
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><SourceDocuments><Payments><Payment><PaymentRefNo>P1</PaymentRefNo><PaymentLine><PaymentLineAmount><Amount>42.50</Amount><CurrencyCode>RON</CurrencyCode><CurrencyAmount>42.50</CurrencyAmount></PaymentLineAmount></PaymentLine></Payment></Payments></SourceDocuments></AuditFile>";
        await new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken);
        Assert.Equal(42.50m, sink.PaymentLine!.Amount);
    }

    [Fact]
    public async Task Master_files_without_dedicated_tables_are_kept_field_by_field()
    {
        var sink = new RecordingSink();
        var xml = $"<AuditFile xmlns=\"{Ns}\"><Header/><MasterFiles>" +
            "<TaxTable><TaxTableEntry><TaxType>300</TaxType><Description>TVA</Description><TaxCodeDetails><TaxCode>310309</TaxCode><BaseRate>1</BaseRate></TaxCodeDetails><TaxCodeDetails><TaxCode>301101</TaxCode></TaxCodeDetails></TaxTableEntry></TaxTable>" +
            "<AnalysisTypeTable><AnalysisTypeTableEntry><AnalysisType>CC</AnalysisType><AnalysisID>C1</AnalysisID></AnalysisTypeTableEntry></AnalysisTypeTable>" +
            "<Owners><Owner><OwnerID>7</OwnerID><Name>Prop</Name></Owner></Owners>" +
            "<Assets><Asset><AssetID>A1</AssetID><Supplier><SupplierName>Furn</SupplierName></Supplier><Valuations><Valuation><AssetValuationType>F</AssetValuationType></Valuation><Valuation><AssetValuationType>T</AssetValuationType></Valuation></Valuations></Asset></Assets>" +
            "</MasterFiles></AuditFile>";
        await new D406StreamingParser(sink).ParseAsync(Guid.NewGuid(), StreamOf(xml), TestContext.Current.CancellationToken);
        sink.Master.RemoveAll(m => m.Kind == "HeaderExtra"); // company name kept for Setari, not a master file

        Assert.Equal(new[] { "TaxCodeDetails", "TaxCodeDetails", "AnalysisTypeTableEntry", "Owner", "Asset" }, sink.Master.Select(m => m.Kind));
        Assert.Equal(new[] { 2L, 3, 4, 5, 6 }, sink.Master.Select(m => m.SourceOrdinal));
        var details = sink.Master[0].Fields.ToDictionary(f => f.Key, f => f.Value);
        Assert.Equal(("300", "310309", "1"), (details["TaxType"], details["TaxCode"], details["BaseRate"]));
        var asset = sink.Master[4].Fields.ToDictionary(f => f.Key, f => f.Value);
        Assert.Equal(("A1", "Furn", "F"), (asset["AssetID"], asset["SupplierName"], asset["AssetValuationType"]));
    }

    private static Stream StreamOf(string xml) => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));

    private sealed class RecordingSink : ID406ImportSink
    {
        public D406Account? Account { get; private set; }
        public D406InvoiceLine? InvoiceLine { get; private set; }
        public D406PaymentLine? PaymentLine { get; private set; }
        public D406TransactionLine? TransactionLine { get; private set; }
        public List<D406TransactionTaxInformation> TaxInformation { get; } = [];
        public List<D406MasterRecord> Master { get; } = [];
        public ValueTask WriteMasterRecordAsync(Guid id, D406MasterRecord row, CancellationToken ct) { Master.Add(row); return ValueTask.CompletedTask; }
        public bool Completed { get; private set; }
        public bool Failed { get; private set; }
        public ValueTask BeginAsync(Guid id, D406Header row, CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask WriteAccountAsync(Guid id, D406Account row, CancellationToken ct) { Account = row; return ValueTask.CompletedTask; }
        public ValueTask WritePartyAsync(Guid id, D406Party row, CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask WriteTaxCodeAsync(Guid id, D406TaxCode row, CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask WriteUomAsync(Guid id, D406Uom row, CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask WriteProductAsync(Guid id, D406Product row, CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask WriteTransactionAsync(Guid id, D406Transaction row, CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask WriteTransactionLineAsync(Guid id, D406TransactionLine row, CancellationToken ct) { TransactionLine = row; return ValueTask.CompletedTask; }
        public ValueTask WriteTransactionTaxInformationAsync(Guid id, D406TransactionTaxInformation row, CancellationToken ct) { TaxInformation.Add(row); return ValueTask.CompletedTask; }
        public ValueTask WriteInvoiceAsync(Guid id, D406Invoice row, CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask WriteInvoiceLineAsync(Guid id, D406InvoiceLine row, CancellationToken ct) { InvoiceLine = row; return ValueTask.CompletedTask; }
        public ValueTask WritePaymentAsync(Guid id, D406Payment row, CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask WritePaymentLineAsync(Guid id, D406PaymentLine row, CancellationToken ct) { PaymentLine = row; return ValueTask.CompletedTask; }
        public ValueTask CompleteAsync(Guid id, D406ImportCounts counts, CancellationToken ct) { Completed = true; return ValueTask.CompletedTask; }
        public ValueTask FailAsync(Guid id, string error, CancellationToken ct) { Failed = true; return ValueTask.CompletedTask; }
    }
}
