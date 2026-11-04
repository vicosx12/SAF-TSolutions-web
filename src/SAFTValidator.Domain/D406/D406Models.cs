namespace SAFTValidator.Domain.D406;
public sealed record D406Header(string NamespaceUri,string? SchemaLocation,string AuditFileVersion,string Country,string Region,DateOnly CreatedDate,string SoftwareId,string SoftwareVersion,string RegistrationNumber,string Currency,int PeriodStart,int PeriodStartYear,int PeriodEnd,int PeriodEndYear,int SegmentIndex,int TotalSegments,string TaxAccountingBasis);
public sealed record D406Account(long SourceOrdinal,string AccountId,string Description,string StandardAccountId,string AccountType,decimal OpeningDebit,decimal OpeningCredit,decimal ClosingDebit,decimal ClosingCredit);
public sealed record D406Party(long SourceOrdinal,string Kind,string PartyId,string AccountId,string RegistrationNumber,string Name,decimal OpeningDebit,decimal OpeningCredit,decimal ClosingDebit,decimal ClosingCredit);
public sealed record D406TaxCode(long SourceOrdinal,string TaxType,string Description,string TaxCode,decimal? Percentage,string? Country,string? StandardTaxCode);
public sealed record D406Uom(long SourceOrdinal,string UnitOfMeasure,string Description);
public sealed record D406Product(long SourceOrdinal,string ProductCode,string Description,string CommodityCode,string UomBase,string UomStandard,decimal ConversionFactor);
public sealed record D406Transaction(long SourceOrdinal,string TransactionId,int Period,int PeriodYear,DateOnly TransactionDate,string Description,DateOnly SystemEntryDate,DateOnly GlPostingDate,string CustomerId,string SupplierId);
public sealed record D406TransactionLine(long SourceOrdinal,long TransactionSourceOrdinal,string TransactionId,string RecordId,string AccountId,string CustomerId,string SupplierId,string Description,decimal DebitAmount,decimal CreditAmount,string CurrencyCode,decimal CurrencyAmount,string TaxType,string TaxCode,decimal TaxBase,decimal TaxAmount);
public sealed record D406TransactionTaxInformation(long SourceOrdinal,long TransactionLineSourceOrdinal,int Ordinal,string TaxType,string TaxCode,decimal? TaxPercentage,decimal? TaxBase,string? TaxBaseDescription,decimal TaxAmount,string TaxCurrencyCode,decimal TaxCurrencyAmount,decimal? TaxExchangeRate,string? TaxExemptionReason,string? TaxDeclarationPeriod);
public sealed record D406Invoice(long SourceOrdinal,string Side,string InvoiceNo,string PartyId,string AccountId,DateOnly InvoiceDate,string InvoiceType,bool SelfBillingIndicator);
public sealed record D406InvoiceLine(long SourceOrdinal,long InvoiceSourceOrdinal,string Side,string InvoiceNo,int LineNumber,string AccountId,string ProductCode,decimal Quantity,decimal UnitPrice,DateOnly TaxPointDate,string Description,decimal LineAmount,string DebitCreditIndicator,string TaxType,string TaxCode,decimal TaxPercentage,decimal TaxBase,decimal TaxAmount);
public sealed record D406Payment(long SourceOrdinal,string PaymentRefNo,DateOnly TransactionDate,string PaymentMethod,string Description);
public sealed record D406PaymentLine(long SourceOrdinal,long PaymentSourceOrdinal,string PaymentRefNo,int LineNumber,string AccountId,string CustomerId,string SupplierId,string DebitCreditIndicator,decimal Amount,string TaxType,string TaxCode,decimal TaxAmount);
public sealed record D406ImportCounts(int Accounts,int Customers,int Suppliers,int TaxCodes,int Uoms,int Products,int Transactions,int TransactionLines,int SalesInvoices,int PurchaseInvoices,int InvoiceLines,int Payments,int PaymentLines);










