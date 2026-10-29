using System.Globalization;using System.Xml;using System.Xml.Linq;using SAFTValidator.Application.D406;using SAFTValidator.Domain.D406;
namespace SAFTValidator.Infrastructure.D406;
public sealed class D406StreamingParser(ID406ImportSink sink)
{
 const string ExpectedNs="mfp:anaf:dgti:d406:declaratie:v1";
 public async Task<D406ImportCounts> ParseAsync(Guid runId,Stream input,CancellationToken ct)
 {
  var settings=new XmlReaderSettings{Async=true,DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,IgnoreComments=true,IgnoreWhitespace=true,MaxCharactersInDocument=2_000_000_000};
  using var r=XmlReader.Create(input,settings);var c=new MutableCounts();long accountOrdinal=0,partyOrdinal=0,taxOrdinal=0,uomOrdinal=0,analysisOrdinal=0,productOrdinal=0,transactionOrdinal=0,glLineOrdinal=0,invoiceOrdinal=0,invoiceLineOrdinal=0,paymentOrdinal=0,paymentLineOrdinal=0;string? section=null,invoiceSide=null;
  try{
   while(await r.ReadAsync()){
    ct.ThrowIfCancellationRequested();if(r.NodeType!=XmlNodeType.Element)continue;var n=r.LocalName;
    if(n=="AuditFile"&&r.NamespaceURI!=ExpectedNs)throw new InvalidDataException($"Namespace D406 neaÈ™teptat: {r.NamespaceURI}");
    if(n=="Header"){var x=await ReadElementAsync(r,ct);await sink.BeginAsync(runId,Header(x),ct);continue;}
    if(n is "SalesInvoices" or "PurchaseInvoices"){section=n;invoiceSide=n=="SalesInvoices"?"Sales":"Purchase";continue;}
    if(n=="Payments"){section=n;continue;}
    if(n=="GeneralLedgerEntries"){section=n;continue;}
    if(n=="Account"&&section is null){var x=await ReadElementAsync(r,ct);await sink.WriteAccountAsync(runId,Account(++accountOrdinal,x),ct);c.Accounts++;continue;}
    if(n is "Customer" or "Supplier"){var x=await ReadElementAsync(r,ct);await sink.WritePartyAsync(runId,Party(++partyOrdinal,x,n),ct);if(n=="Customer")c.Customers++;else c.Suppliers++;continue;}
    if(n=="TaxTableEntry"){var x=await ReadElementAsync(r,ct);await sink.WriteTaxCodeAsync(runId,Tax(++taxOrdinal,x),ct);c.TaxCodes++;continue;}
    if(n=="UOMTableEntry"){var x=await ReadElementAsync(r,ct);await sink.WriteUomAsync(runId,new(++uomOrdinal,T(x,"UnitOfMeasure"),T(x,"Description")),ct);c.Uoms++;continue;}
    if(n=="AnalysisTypeTableEntry"){var x=await ReadElementAsync(r,ct);await sink.WriteAnalysisTypeAsync(runId,new(++analysisOrdinal,T(x,"AnalysisID"),T(x,"AnalysisIDDescription"),T(x,"AnalysisType"),T(x,"AnalysisTypeDescription"),T(x,"NID"),T(x,"CentruCost")),ct);c.AnalysisTypes++;continue;}
    if(n=="Product"){var x=await ReadElementAsync(r,ct);await sink.WriteProductAsync(runId,Product(++productOrdinal,x),ct);c.Products++;continue;}
    if(n=="Transaction"&&section=="GeneralLedgerEntries"){var x=await ReadElementAsync(r,ct);var tx=Transaction(++transactionOrdinal,x);await sink.WriteTransactionAsync(runId,tx,ct);c.Transactions++;foreach(var le in E(x,"TransactionLine")){await sink.WriteTransactionLineAsync(runId,TransactionLine(++glLineOrdinal,tx.SourceOrdinal,tx.TransactionId,le),ct);c.TransactionLines++;}continue;}
    if(n=="Invoice"&&invoiceSide is not null){var x=await ReadElementAsync(r,ct);var inv=Invoice(++invoiceOrdinal,x,invoiceSide);await sink.WriteInvoiceAsync(runId,inv,ct);if(invoiceSide=="Sales")c.SalesInvoices++;else c.PurchaseInvoices++;foreach(var le in E(x,"InvoiceLine")){await sink.WriteInvoiceLineAsync(runId,InvoiceLine(++invoiceLineOrdinal,inv.SourceOrdinal,inv.Side,inv.InvoiceNo,le),ct);c.InvoiceLines++;}continue;}
    if(n=="Payment"&&section=="Payments"){var x=await ReadElementAsync(r,ct);var p=Payment(++paymentOrdinal,x);await sink.WritePaymentAsync(runId,p,ct);c.Payments++;var i=0;foreach(var le in E(x,"PaymentLine")){await sink.WritePaymentLineAsync(runId,PaymentLine(++paymentLineOrdinal,p.SourceOrdinal,p.PaymentRefNo,++i,le),ct);c.PaymentLines++;}continue;}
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
 static string T(XElement x,string n)=>x.Descendants().FirstOrDefault(e=>e.Name.LocalName==n)?.Value.Trim()??"";
 static IEnumerable<XElement> E(XElement x,string n)=>x.Elements().Where(e=>e.Name.LocalName==n);
 static decimal D(XElement x,string n)=>decimal.TryParse(T(x,n),NumberStyles.Any,CultureInfo.InvariantCulture,out var v)?v:0m;
 static int I(XElement x,string n)=>int.TryParse(T(x,n),out var v)?v:0;
 static DateOnly Dt(XElement x,string n)=>DateOnly.TryParse(T(x,n),CultureInfo.InvariantCulture,DateTimeStyles.None,out var v)?v:default;
 static bool B(XElement x,string n)=>T(x,n) is "1" or "true" or "True";
 static XElement? X(XElement x,string n)=>x.Descendants().FirstOrDefault(e=>e.Name.LocalName==n);
 static D406Header Header(XElement x)=>new(x.Name.NamespaceName,x.Attribute(XName.Get("schemaLocation","http://www.w3.org/2001/XMLSchema-instance"))?.Value,T(x,"AuditFileVersion"),T(x,"AuditFileCountry"),T(x,"AuditFileRegion"),Dt(x,"AuditFileDateCreated"),T(x,"SoftwareID"),T(x,"SoftwareVersion"),T(x,"RegistrationNumber"),T(x,"DefaultCurrencyCode"),I(x,"PeriodStart"),I(x,"PeriodStartYear"),I(x,"PeriodEnd"),I(x,"PeriodEndYear"),I(x,"SegmentIndex"),I(x,"TotalSegmentsInsequence"),T(x,"TaxAccountingBasis"));
 static D406Account Account(long ordinal,XElement x)=>new(ordinal,T(x,"AccountID"),T(x,"AccountDescription"),T(x,"StandardAccountID"),T(x,"AccountType"),D(x,"OpeningDebitBalance"),D(x,"OpeningCreditBalance"),D(x,"ClosingDebitBalance"),D(x,"ClosingCreditBalance"));
 static D406Party Party(long ordinal,XElement x,string kind)=>new(ordinal,kind,T(x,kind+"ID"),T(x,"AccountID"),T(x,"RegistrationNumber"),T(x,"Name"),D(x,"OpeningDebitBalance"),D(x,"OpeningCreditBalance"),D(x,"ClosingDebitBalance"),D(x,"ClosingCreditBalance"));
 static D406TaxCode Tax(long ordinal,XElement x){var d=X(x,"TaxCodeDetails")??x;return new(ordinal,T(x,"TaxType"),T(x,"Description"),T(d,"TaxCode"),decimal.TryParse(T(d,"TaxPercentage"),NumberStyles.Any,CultureInfo.InvariantCulture,out var p)?p:null,T(d,"Country"),T(d,"StandardTaxCode"));}
 static D406Product Product(long ordinal,XElement x)=>new(ordinal,T(x,"ProductCode"),T(x,"Description"),T(x,"ProductCommodityCode"),T(x,"UOMBase"),T(x,"UOMStandard"),D(x,"UOMToUOMBaseConversionFactor"));
 static D406Transaction Transaction(long ordinal,XElement x)=>new(ordinal,T(x,"TransactionID"),I(x,"Period"),I(x,"PeriodYear"),Dt(x,"TransactionDate"),T(x,"Description"),Dt(x,"SystemEntryDate"),Dt(x,"GLPostingDate"),T(x,"CustomerID"),T(x,"SupplierID"));
 static (decimal,string,decimal) Amt(XElement x,string n){var a=X(x,n);return a is null?(0m,"",0m):(D(a,"Amount"),T(a,"CurrencyCode"),D(a,"CurrencyAmount"));}
 static (string,string,decimal,decimal) TaxInfo(XElement x){var t=X(x,"TaxInformation");return t is null?("","",0,0):(T(t,"TaxType"),T(t,"TaxCode"),D(t,"TaxBase"),D(t,"TaxAmount"));}
 static D406TransactionLine TransactionLine(long ordinal,long transactionOrdinal,string tx,XElement x){var debit=Amt(x,"DebitAmount");var credit=Amt(x,"CreditAmount");var tax=TaxInfo(x);return new(ordinal,transactionOrdinal,tx,T(x,"RecordID"),T(x,"AccountID"),T(x,"CustomerID"),T(x,"SupplierID"),T(x,"Description"),debit.Item1,credit.Item1,debit.Item2.Length>0?debit.Item2:credit.Item2,debit.Item3!=0?debit.Item3:credit.Item3,tax.Item1,tax.Item2,D(X(x,"TaxInformation")??x,"TaxAmount"));}
 static D406Invoice Invoice(long ordinal,XElement x,string side)=>new(ordinal,side,T(x,"InvoiceNo"),T(x,side=="Sales"?"CustomerID":"SupplierID"),T(x,"AccountID"),Dt(x,"InvoiceDate"),T(x,"InvoiceType"),B(x,"SelfBillingIndicator"));
 static D406InvoiceLine InvoiceLine(long ordinal,long invoiceOrdinal,string side,string no,XElement x){var tax=TaxInfo(x);return new(ordinal,invoiceOrdinal,side,no,I(x,"LineNumber"),T(x,"AccountID"),T(x,"ProductCode"),D(x,"Quantity"),D(x,"UnitPrice"),Dt(x,"TaxPointDate"),T(x,"Description"),D(x,"InvoiceLineAmount"),T(x,"DebitCreditIndicator"),tax.Item1,tax.Item2,D(X(x,"TaxInformation")??x,"TaxPercentage"),tax.Item3,D(X(x,"TaxInformation")??x,"TaxAmount"));}
 static D406Payment Payment(long ordinal,XElement x)=>new(ordinal,T(x,"PaymentRefNo"),Dt(x,"TransactionDate"),T(x,"PaymentMethod"),T(x,"Description"));
 static D406PaymentLine PaymentLine(long ordinal,long paymentOrdinal,string no,int i,XElement x){var tax=TaxInfo(x);return new(ordinal,paymentOrdinal,no,i,T(x,"AccountID"),T(x,"CustomerID"),T(x,"SupplierID"),T(x,"DebitCreditIndicator"),D(x,"PaymentLineAmount"),tax.Item1,tax.Item2,D(X(x,"TaxInformation")??x,"TaxAmount"));}
 sealed class MutableCounts{public int Accounts,Customers,Suppliers,TaxCodes,Uoms,AnalysisTypes,Products,Transactions,TransactionLines,SalesInvoices,PurchaseInvoices,InvoiceLines,Payments,PaymentLines;public D406ImportCounts Freeze()=>new(Accounts,Customers,Suppliers,TaxCodes,Uoms,Products,Transactions,TransactionLines,SalesInvoices,PurchaseInvoices,InvoiceLines,Payments,PaymentLines,AnalysisTypes);}
}











