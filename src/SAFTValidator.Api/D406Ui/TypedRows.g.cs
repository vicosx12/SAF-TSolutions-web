#nullable enable
namespace SAFTValidator.Api.D406Ui;
public abstract record D406Row {
 public Guid RunId {get;init;}
 public long? SourceOrdinal {get;init;}
 public long? ParentOrdinal {get;init;}
 public string Identity {get;init;} = "";
 public IReadOnlyDictionary<string,object?> Cells {get;init;} = new Dictionary<string,object?>();
}
public sealed record HeaderRow : D406Row {
 public string? RUN_ID {get;init;}
 public string? AUDIT_VERSION {get;init;}
 public string? COUNTRY {get;init;}
 public string? REGION {get;init;}
 public DateTime? CREATED_DATE {get;init;}
 public string? SOFTWARE_ID {get;init;}
 public string? SOFTWARE_VERSION {get;init;}
 public string? REGISTRATION_NO {get;init;}
 public string? CURRENCY_CODE {get;init;}
 public int? PERIOD_START {get;init;}
 public int? PERIOD_START_YEAR {get;init;}
 public int? PERIOD_END {get;init;}
 public int? PERIOD_END_YEAR {get;init;}
 public int? SEGMENT_INDEX {get;init;}
 public int? TOTAL_SEGMENTS {get;init;}
 public string? TAX_ACCOUNTING_BASIS {get;init;}
}
public sealed record AccountRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? ACCOUNT_ID {get;init;}
 public string? DESCRIPTION {get;init;}
 public string? STANDARD_ACCOUNT_ID {get;init;}
 public string? ACCOUNT_TYPE {get;init;}
 public decimal? OPENING_DEBIT {get;init;}
 public decimal? OPENING_CREDIT {get;init;}
 public decimal? CLOSING_DEBIT {get;init;}
 public decimal? CLOSING_CREDIT {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
}
public sealed record PartyRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? PARTY_KIND {get;init;}
 public string? PARTY_ID {get;init;}
 public string? ACCOUNT_ID {get;init;}
 public string? REGISTRATION_NO {get;init;}
 public string? NAME {get;init;}
 public decimal? OPENING_DEBIT {get;init;}
 public decimal? OPENING_CREDIT {get;init;}
 public decimal? CLOSING_DEBIT {get;init;}
 public decimal? CLOSING_CREDIT {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
}
public sealed record TaxCodeRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? TAX_TYPE {get;init;}
 public string? TAX_CODE {get;init;}
 public string? DESCRIPTION {get;init;}
 public decimal? PERCENTAGE {get;init;}
 public string? COUNTRY {get;init;}
 public string? STANDARD_TAX_CODE {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
}
public sealed record UomRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? UOM_CODE {get;init;}
 public string? DESCRIPTION {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
}
public sealed record ProductRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? PRODUCT_CODE {get;init;}
 public string? DESCRIPTION {get;init;}
 public string? COMMODITY_CODE {get;init;}
 public string? UOM_BASE {get;init;}
 public string? UOM_STANDARD {get;init;}
 public decimal? CONVERSION_FACTOR {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
}
public sealed record GlTransactionRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? TRANSACTION_ID {get;init;}
 public int? PERIOD_NO {get;init;}
 public int? PERIOD_YEAR {get;init;}
 public DateTime? TRANSACTION_DATE {get;init;}
 public string? DESCRIPTION {get;init;}
 public DateTime? SYSTEM_ENTRY_DATE {get;init;}
 public DateTime? GL_POSTING_DATE {get;init;}
 public string? CUSTOMER_ID {get;init;}
 public string? SUPPLIER_ID {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
}
public sealed record GlLineRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? TRANSACTION_ID {get;init;}
 public string? RECORD_ID {get;init;}
 public string? ACCOUNT_ID {get;init;}
 public string? CUSTOMER_ID {get;init;}
 public string? SUPPLIER_ID {get;init;}
 public string? DESCRIPTION {get;init;}
 public decimal? DEBIT_AMOUNT {get;init;}
 public decimal? CREDIT_AMOUNT {get;init;}
 public string? CURRENCY_CODE {get;init;}
 public decimal? CURRENCY_AMOUNT {get;init;}
 public string? TAX_TYPE {get;init;}
 public string? TAX_CODE {get;init;}
 public decimal? TAX_BASE {get;init;}
 public decimal? TAX_AMOUNT {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
 public long? TRANSACTION_SOURCE_ORDINAL {get;init;}
}
public sealed record GlTaxRow : D406Row { }
public sealed record InvoiceRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? SIDE {get;init;}
 public string? INVOICE_NO {get;init;}
 public string? PARTY_ID {get;init;}
 public string? ACCOUNT_ID {get;init;}
 public DateTime? INVOICE_DATE {get;init;}
 public string? INVOICE_TYPE {get;init;}
 public int? SELF_BILLING {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
}
public sealed record InvoiceLineRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? SIDE {get;init;}
 public string? INVOICE_NO {get;init;}
 public int? LINE_NO {get;init;}
 public string? ACCOUNT_ID {get;init;}
 public string? PRODUCT_CODE {get;init;}
 public decimal? QUANTITY {get;init;}
 public decimal? UNIT_PRICE {get;init;}
 public DateTime? TAX_POINT_DATE {get;init;}
 public string? DESCRIPTION {get;init;}
 public decimal? LINE_AMOUNT {get;init;}
 public string? DEBIT_CREDIT_IND {get;init;}
 public string? TAX_TYPE {get;init;}
 public string? TAX_CODE {get;init;}
 public decimal? TAX_PERCENTAGE {get;init;}
 public decimal? TAX_BASE {get;init;}
 public decimal? TAX_AMOUNT {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
 public long? INVOICE_SOURCE_ORDINAL {get;init;}
}
public sealed record PaymentRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? PAYMENT_REF_NO {get;init;}
 public DateTime? TRANSACTION_DATE {get;init;}
 public string? PAYMENT_METHOD {get;init;}
 public string? DESCRIPTION {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
}
public sealed record PaymentLineRow : D406Row {
 public string? ID {get;init;}
 public string? RUN_ID {get;init;}
 public string? PAYMENT_REF_NO {get;init;}
 public int? LINE_NO {get;init;}
 public string? ACCOUNT_ID {get;init;}
 public string? CUSTOMER_ID {get;init;}
 public string? SUPPLIER_ID {get;init;}
 public string? DEBIT_CREDIT_IND {get;init;}
 public decimal? AMOUNT {get;init;}
 public string? TAX_TYPE {get;init;}
 public string? TAX_CODE {get;init;}
 public decimal? TAX_AMOUNT {get;init;}
 public long? SOURCE_ORDINAL {get;init;}
 public long? PAYMENT_SOURCE_ORDINAL {get;init;}
}
public static class D406RowFactory {
 public static D406Row Create(string table, Guid runId, Dictionary<string,object?> cells) {
  D406Row row = table switch {
   "D406_HEADER" => new HeaderRow(),
   "D406_ACCOUNT" => new AccountRow(),
   "D406_PARTY" => new PartyRow(),
   "D406_TAX_CODE" => new TaxCodeRow(),
   "D406_UOM" => new UomRow(),
   "D406_PRODUCT" => new ProductRow(),
   "D406_GL_TRANSACTION" => new GlTransactionRow(),
   "D406_GL_LINE" => new GlLineRow(),
   "D406_GL_TAX_INFORMATION" => new GlTaxRow(),
   "D406_INVOICE" => new InvoiceRow(),
   "D406_INVOICE_LINE" => new InvoiceLineRow(),
   "D406_PAYMENT" => new PaymentRow(),
   "D406_PAYMENT_LINE" => new PaymentLineRow(),
   _ => throw new ArgumentException("Unknown table")
  };
  foreach(var property in row.GetType().GetProperties()) {
   if(!cells.TryGetValue(property.Name,out var value) || value is null) continue;
   var target = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
   property.SetValue(row, target == typeof(string) ? Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture) : Convert.ChangeType(value,target,System.Globalization.CultureInfo.InvariantCulture));
  }
  long? Ord(string key) => cells.TryGetValue(key,out var v) && v is not null ? Convert.ToInt64(v) : null;
  var source = Ord("SOURCE_ORDINAL");
  var parent = Ord("GL_LINE_SOURCE_ORDINAL") ?? Ord("TRANSACTION_SOURCE_ORDINAL") ?? Ord("INVOICE_SOURCE_ORDINAL") ?? Ord("PAYMENT_SOURCE_ORDINAL");
  return row with { RunId=runId, SourceOrdinal=source, ParentOrdinal=parent, Identity=source?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? runId.ToString(), Cells=cells };
 }
}