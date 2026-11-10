using System.Globalization;using System.Xml;using System.Xml.Linq;using SAFTValidator.Application.D406;using SAFTValidator.Domain.D406;
namespace SAFTValidator.Infrastructure.D406;
public sealed class D406StreamingParser(ID406ImportSink sink, Action<string,D406ImportCounts>? onProgress = null)
{
 const string ExpectedNs="mfp:anaf:dgti:d406:declaratie:v1";
 public async Task<D406ImportCounts> ParseAsync(Guid runId,Stream input,CancellationToken ct)
 {
  var settings=new XmlReaderSettings{Async=true,DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,IgnoreComments=true,IgnoreWhitespace=true,MaxCharactersInDocument=2_000_000_000};
  using var r=XmlReader.Create(input,settings);var c=new MutableCounts();long masterOrdinal=0,accountOrdinal=0,partyOrdinal=0,taxOrdinal=0,uomOrdinal=0,productOrdinal=0,transactionOrdinal=0,glLineOrdinal=0,invoiceOrdinal=0,invoiceLineOrdinal=0,paymentOrdinal=0,paymentLineOrdinal=0,glTaxInformationOrdinal=0;string? section=null,invoiceSide=null;string journalId="";
  void Report(string stage)=>onProgress?.Invoke(stage,c.Freeze());
  try{
   while(await r.ReadAsync()){
    ct.ThrowIfCancellationRequested();if(r.NodeType!=XmlNodeType.Element)continue;var n=r.LocalName;
    if(n=="AuditFile"&&r.NamespaceURI!=ExpectedNs)throw new InvalidDataException($"Namespace D406 neaÈ™teptat: {r.NamespaceURI}");
    if(n=="Header"){var x=await ReadElementAsync(r,ct);await sink.BeginAsync(runId,Header(x),ct);await sink.WriteMasterRecordAsync(runId,Extra(++masterOrdinal,"HeaderExtra",0,x,X(x,"Company"),"Name"),ct);continue;}
    if(n is "SalesInvoices" or "PurchaseInvoices"){section=n;invoiceSide=n=="SalesInvoices"?"Sales":"Purchase";continue;}
    if(n=="Payments"){section=n;continue;}
    if(n=="GeneralLedgerEntries"){section=n;continue;}
    if(n=="Account"&&section is null){var x=await ReadElementAsync(r,ct);await sink.WriteAccountAsync(runId,Account(++accountOrdinal,x),ct);c.Accounts++;Report("Account");continue;}
    if(n is "Customer" or "Supplier"){var x=await ReadElementAsync(r,ct);await sink.WritePartyAsync(runId,Party(++partyOrdinal,x,n),ct);if(n=="Customer")c.Customers++;else c.Suppliers++;Report(n);continue;}
    if(n=="TaxTableEntry"){var x=await ReadElementAsync(r,ct);await sink.WriteTaxCodeAsync(runId,Tax(++taxOrdinal,x),ct);foreach(var d in E(x,"TaxCodeDetails"))await sink.WriteMasterRecordAsync(runId,Master(++masterOrdinal,"TaxCodeDetails",d,("TaxType",T(x,"TaxType"))),ct);c.TaxCodes++;Report("TaxTableEntry");continue;}
    if(n=="UOMTableEntry"){var x=await ReadElementAsync(r,ct);await sink.WriteUomAsync(runId,new(++uomOrdinal,T(x,"UnitOfMeasure"),T(x,"Description")),ct);c.Uoms++;Report("UOMTableEntry");continue;}
    if(n=="Product"){var x=await ReadElementAsync(r,ct);await sink.WriteProductAsync(runId,Product(++productOrdinal,x),ct);c.Products++;Report("Product");continue;}
    if(section is null&&n is "AnalysisTypeTableEntry" or "MovementTypeTableEntry" or "PhysicalStockEntry" or "Owner" or "Asset"){var x=await ReadElementAsync(r,ct);await sink.WriteMasterRecordAsync(runId,Master(++masterOrdinal,n,x),ct);Report(n);continue;}
    if(section=="GeneralLedgerEntries"&&n=="Journal"){journalId="";continue;}
    if(section=="GeneralLedgerEntries"&&n=="JournalID"){journalId=(await ReadElementAsync(r,ct)).Value.Trim();continue;}
    if(section is "GeneralLedgerEntries" or "SalesInvoices" or "PurchaseInvoices" or "Payments"&&n is "NumberOfEntries" or "TotalDebit" or "TotalCredit"){var x=await ReadElementAsync(r,ct);await sink.WriteMasterRecordAsync(runId,new(++masterOrdinal,section+"Totals",[new(n,x.Value.Trim())]),ct);continue;}
    if(n=="Transaction"&&section=="GeneralLedgerEntries"){var x=await ReadElementAsync(r,ct);var tx=Transaction(++transactionOrdinal,x) with {JournalId=journalId};await sink.WriteTransactionAsync(runId,tx,ct);c.Transactions++;foreach(var le in E(x,"TransactionLine")){var line=TransactionLine(++glLineOrdinal,tx.SourceOrdinal,tx.TransactionId,le);await sink.WriteTransactionLineAsync(runId,line,ct);var childTaxOrdinal=0;foreach(var taxEntry in E(le,"TaxInformation")){await sink.WriteTransactionTaxInformationAsync(runId,TransactionTaxInformation(++glTaxInformationOrdinal,line.SourceOrdinal,++childTaxOrdinal,taxEntry),ct);}c.TransactionLines++;}Report("Transaction");continue;}
    if(n=="Invoice"&&invoiceSide is not null){var x=await ReadElementAsync(r,ct);var inv=Invoice(++invoiceOrdinal,x,invoiceSide);await sink.WriteInvoiceAsync(runId,inv,ct);await sink.WriteMasterRecordAsync(runId,Extra(++masterOrdinal,"InvoiceExtra",inv.SourceOrdinal,x,X(x,"BillingAddress"),"City","Region","Country","StreetName","Number","PostalCode"),ct);if(invoiceSide=="Sales")c.SalesInvoices++;else c.PurchaseInvoices++;foreach(var le in E(x,"InvoiceLine")){await sink.WriteInvoiceLineAsync(runId,InvoiceLine(++invoiceLineOrdinal,inv.SourceOrdinal,inv.Side,inv.InvoiceNo,le),ct);await sink.WriteMasterRecordAsync(runId,Extra(++masterOrdinal,"InvoiceLineExtra",invoiceLineOrdinal,le,le,"GoodsServicesID","ProductDescription","InvoiceUOM","CurrencyCode","CurrencyAmount","ExchangeRate","TaxPercentage"),ct);c.InvoiceLines++;}Report("Invoice");continue;}
    if(n=="Payment"&&section=="Payments"){var x=await ReadElementAsync(r,ct);var p=Payment(++paymentOrdinal,x);await sink.WritePaymentAsync(runId,p,ct);c.Payments++;var i=0;foreach(var le in E(x,"PaymentLine")){await sink.WritePaymentLineAsync(runId,PaymentLine(++paymentLineOrdinal,p.SourceOrdinal,p.PaymentRefNo,++i,le),ct);await sink.WriteMasterRecordAsync(runId,Extra(++masterOrdinal,"PaymentLineExtra",paymentLineOrdinal,le,le,"CurrencyCode","CurrencyAmount","ExchangeRate","TaxPercentage","TaxPointDate","TaxBase"),ct);c.PaymentLines++;}Report("Payment");continue;}
   }
   var result=c.Freeze();await sink.CompleteAsync(runId,result,ct);return result;
  }
catch (Exception ex)
{
    try
    {
        await sink.FailAsync(
            runId,
            ex.Message,
            CancellationToken.None);
    }
    catch (Exception rollbackEx)
    {
        throw new InvalidOperationException(
            "D406 import failed and rollback also failed. " +
            $"ImportError=[{ex.GetType().Name}] {ex.Message}; " +
            $"RollbackError=[{rollbackEx.GetType().Name}] " +
            $"{rollbackEx.Message}",
            ex);
    }

    throw;
}
 }
 static async Task<XElement> ReadElementAsync(XmlReader r,CancellationToken ct){using var sub=r.ReadSubtree();await sub.ReadAsync();return await XElement.LoadAsync(sub,LoadOptions.None,ct);}
 // Desktop cursors keep one column per leaf name, so the first occurrence wins (e.g. Asset.Valuations).
 // Desktop grid columns the typed tables do not keep (BillingAddress, UOM, currency...); Owner is the invoice / line / payment line SOURCE_ORDINAL.
 static D406MasterRecord Extra(long ordinal,string kind,long owner,XElement x,XElement? scope,params string[] names){var fields=new List<KeyValuePair<string,string>>{new("Owner",owner.ToString(CultureInfo.InvariantCulture))};foreach(var n in names){var v=scope is null?"":T(scope,n);if(v.Length==0&&!ReferenceEquals(scope,x))v=T(x,n);if(v.Length>0)fields.Add(new(n,v));}return new(ordinal,kind,fields);}
 static D406MasterRecord Master(long ordinal,string kind,XElement x,params (string Key,string Value)[] extra){var fields=new List<KeyValuePair<string,string>>();var seen=new HashSet<string>(StringComparer.Ordinal);foreach(var (k,v) in extra)if(seen.Add(k))fields.Add(new(k,v));foreach(var e in x.Descendants().Where(e=>!e.HasElements)){var k=e.Name.LocalName;if(seen.Add(k))fields.Add(new(k,e.Value.Trim()));}return new(ordinal,kind,fields);}
 static string T(XElement x,string n)=>x.Descendants().FirstOrDefault(e=>e.Name.LocalName==n)?.Value.Trim()??"";
 static IEnumerable<XElement> E(XElement x,string n)=>x.Elements().Where(e=>e.Name.LocalName==n);
 static decimal D(XElement x,string n){var text=T(x,n);if(text.Length==0)return 0m;if(decimal.TryParse(text,NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var v))return v;throw new FormatException($"Invalid decimal value '{text}' in {n}.");}
 static int I(XElement x,string n){var text=T(x,n);if(text.Length==0)return 0;if(int.TryParse(text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var v))return v;throw new FormatException($"Invalid integer value '{text}' in {n}.");}
 static DateOnly Dt(XElement x,string n){var text=T(x,n);if(text.Length==0)return default;if(DateOnly.TryParse(text,CultureInfo.InvariantCulture,DateTimeStyles.None,out var v))return v;throw new FormatException($"Invalid date value '{text}' in {n}.");}
 static bool B(XElement x,string n)=>T(x,n) is "1" or "true" or "True";
 static XElement? X(XElement x,string n)=>x.Descendants().FirstOrDefault(e=>e.Name.LocalName==n);
 static D406Header Header(XElement x)=>new(x.Name.NamespaceName,x.Attribute(XName.Get("schemaLocation","http://www.w3.org/2001/XMLSchema-instance"))?.Value,T(x,"AuditFileVersion"),T(x,"AuditFileCountry"),T(x,"AuditFileRegion"),Dt(x,"AuditFileDateCreated"),T(x,"SoftwareID"),T(x,"SoftwareVersion"),T(x,"RegistrationNumber"),T(x,"DefaultCurrencyCode"),I(x,"PeriodStart"),I(x,"PeriodStartYear"),I(x,"PeriodEnd"),I(x,"PeriodEndYear"),I(x,"SegmentIndex"),I(x,"TotalSegmentsInsequence"),T(x,"TaxAccountingBasis"));
 static D406Account Account(long ordinal,XElement x)=>new(ordinal,T(x,"AccountID"),T(x,"AccountDescription"),T(x,"StandardAccountID"),T(x,"AccountType"),D(x,"OpeningDebitBalance"),D(x,"OpeningCreditBalance"),D(x,"ClosingDebitBalance"),D(x,"ClosingCreditBalance"));
 static D406Party Party(long ordinal,XElement x,string kind)=>new(ordinal,kind,T(x,kind+"ID"),T(x,"AccountID"),T(x,"RegistrationNumber"),T(x,"Name"),D(x,"OpeningDebitBalance"),D(x,"OpeningCreditBalance"),D(x,"ClosingDebitBalance"),D(x,"ClosingCreditBalance"));
 static D406TaxCode Tax(long ordinal,XElement x){var d=X(x,"TaxCodeDetails")??x;var percentage=T(d,"TaxPercentage");decimal? parsed=null;if(percentage.Length>0){if(decimal.TryParse(percentage,NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var value))parsed=value;else throw new FormatException($"Invalid decimal value '{percentage}' in TaxPercentage.");}return new(ordinal,T(x,"TaxType"),T(x,"Description"),T(d,"TaxCode"),parsed,T(d,"Country"),T(d,"StandardTaxCode"));}
 static D406Product Product(long ordinal,XElement x)=>new(ordinal,T(x,"ProductCode"),T(x,"Description"),T(x,"ProductCommodityCode"),T(x,"UOMBase"),T(x,"UOMStandard"),D(x,"UOMToUOMBaseConversionFactor"));
 static D406Transaction Transaction(long ordinal,XElement x)=>new(ordinal,T(x,"TransactionID"),I(x,"Period"),I(x,"PeriodYear"),Dt(x,"TransactionDate"),T(x,"Description"),Dt(x,"SystemEntryDate"),Dt(x,"GLPostingDate"),T(x,"CustomerID"),T(x,"SupplierID"));
 static (decimal,string,decimal) Amt(XElement x,string n){var a=X(x,n);return a is null?(0m,"",0m):(D(a,"Amount"),T(a,"CurrencyCode"),D(a,"CurrencyAmount"));}
 static decimal? OptionalDecimal(XElement x,string name,int scale=6){var value=T(x,name);if(value.Length==0)return null;return ParseTaxDecimal(value,name,scale);}
 static decimal ParseTaxDecimal(string value,string name,int scale){if(!decimal.TryParse(value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var parsed))throw new FormatException($"Invalid decimal value '{value}' in {name}.");if(decimal.Round(parsed,scale)!=parsed||Math.Abs(parsed)>=Pow10(18-scale))throw new FormatException($"Value '{value}' in {name} exceeds DECIMAL(18, {scale}) storage precision; refusing to round or truncate it.");return parsed;}
 static decimal Pow10(int power){var value=1m;for(var i=0;i<power;i++)value*=10m;return value;}
 static decimal AmountValue(XElement? amount){if(amount is null)return 0m;var nested=X(amount,"Amount");if(nested is not null)return ParseTaxDecimal(nested.Value.Trim(),"TaxAmount.Amount",2);var text=amount.Value.Trim();return text.Length==0?0m:ParseTaxDecimal(text,"TaxAmount",2);}
 static string? EmptyToNull(string x)=>x.Length==0?null:x;
 static D406TransactionTaxInformation TransactionTaxInformation(long sourceOrdinal,long lineOrdinal,int ordinal,XElement x){var amount=X(x,"TaxAmount");return new(sourceOrdinal,lineOrdinal,ordinal,T(x,"TaxType"),T(x,"TaxCode"),OptionalDecimal(x,"TaxPercentage"),OptionalDecimal(x,"TaxBase"),EmptyToNull(T(x,"TaxBaseDescription")),AmountValue(amount),amount is null?"":T(amount,"CurrencyCode"),amount is null?0m:(OptionalDecimal(amount,"CurrencyAmount",2)??0m),amount is null?null:OptionalDecimal(amount,"ExchangeRate",6),EmptyToNull(T(x,"TaxExemptionReason")),EmptyToNull(T(x,"TaxDeclarationPeriod")));}
 static (string,string,decimal,decimal) TaxInfo(XElement x){var t=X(x,"TaxInformation");return t is null?("","",0,0):(T(t,"TaxType"),T(t,"TaxCode"),D(t,"TaxBase"),AmountValue(X(t,"TaxAmount")));}
 static D406TransactionLine TransactionLine(long ordinal,long transactionOrdinal,string tx,XElement x){var debit=Amt(x,"DebitAmount");var credit=Amt(x,"CreditAmount");var tax=TaxInfo(x);var rateFrom=X(x,"CreditAmount")??X(x,"DebitAmount");var rate=rateFrom is null?0m:D(rateFrom,"ExchangeRate");return new(ordinal,transactionOrdinal,tx,T(x,"RecordID"),T(x,"AccountID"),T(x,"CustomerID"),T(x,"SupplierID"),T(x,"Description"),debit.Item1,credit.Item1,debit.Item2.Length>0?debit.Item2:credit.Item2,debit.Item3!=0?debit.Item3:credit.Item3,tax.Item1,tax.Item2,tax.Item3,AmountValue(X(x,"TaxInformation") is { } info?X(info,"TaxAmount"):X(x,"TaxAmount")),rate);}
 static D406Invoice Invoice(long ordinal,XElement x,string side)=>new(ordinal,side,T(x,"InvoiceNo"),T(x,side=="Sales"?"CustomerID":"SupplierID"),T(x,"AccountID"),Dt(x,"InvoiceDate"),T(x,"InvoiceType"),B(x,"SelfBillingIndicator"));
 static D406InvoiceLine InvoiceLine(long ordinal,long invoiceOrdinal,string side,string no,XElement x){var tax=TaxInfo(x);return new(ordinal,invoiceOrdinal,side,no,I(x,"LineNumber"),T(x,"AccountID"),T(x,"ProductCode"),D(x,"Quantity"),D(x,"UnitPrice"),Dt(x,"TaxPointDate"),T(x,"Description"),AmountValue(X(x,"InvoiceLineAmount")),T(x,"DebitCreditIndicator"),tax.Item1,tax.Item2,D(X(x,"TaxInformation")??x,"TaxPercentage"),tax.Item3,AmountValue(X(x,"TaxInformation") is { } info?X(info,"TaxAmount"):X(x,"TaxAmount")));}
 static D406Payment Payment(long ordinal,XElement x)=>new(ordinal,T(x,"PaymentRefNo"),Dt(x,"TransactionDate"),T(x,"PaymentMethod"),T(x,"Description"));
 static D406PaymentLine PaymentLine(long ordinal,long paymentOrdinal,string no,int i,XElement x){var tax=TaxInfo(x);return new(ordinal,paymentOrdinal,no,i,T(x,"AccountID"),T(x,"CustomerID"),T(x,"SupplierID"),T(x,"DebitCreditIndicator"),AmountValue(X(x,"PaymentLineAmount")),tax.Item1,tax.Item2,AmountValue(X(x,"TaxInformation") is { } info?X(info,"TaxAmount"):X(x,"TaxAmount")));}
 sealed class MutableCounts{public int Accounts,Customers,Suppliers,TaxCodes,Uoms,Products,Transactions,TransactionLines,SalesInvoices,PurchaseInvoices,InvoiceLines,Payments,PaymentLines;public D406ImportCounts Freeze()=>new(Accounts,Customers,Suppliers,TaxCodes,Uoms,Products,Transactions,TransactionLines,SalesInvoices,PurchaseInvoices,InvoiceLines,Payments,PaymentLines);}
}











