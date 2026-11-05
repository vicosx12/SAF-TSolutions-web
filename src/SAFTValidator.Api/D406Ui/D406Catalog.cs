namespace SAFTValidator.Api.D406Ui;
public sealed record GridSpec(string Key,string Group,string Label,string Table,string? DesktopGrid,string? Filter,string? ParentField);
public static class D406Catalog {
 public static readonly GridSpec[] All = [
 new("header","D406","Antet","D406_HEADER",null,null,null),
 new("accounts","MasterFiles","Conturi","D406_ACCOUNT","GridGeneralLedgerAccounts",null,null),
 new("customers","MasterFiles","Clienti","D406_PARTY","GridCustomers","PARTY_KIND='Customer'",null),
 new("suppliers","MasterFiles","Furnizori","D406_PARTY","GridSuppliers","PARTY_KIND='Supplier'",null),
 new("tax","MasterFiles","Taxe","D406_TAX_CODE","GridTaxTable",null,null),
 new("uom","MasterFiles","Unitati de masura","D406_UOM","GridUOMTable",null,null),
 new("products","MasterFiles","Produse","D406_PRODUCT","GridProducts",null,null),
 new("transactions","GeneralLedgerEntries","Tranzactii","D406_GL_TRANSACTION","GridGeneralLedgerEntries",null,null),
 new("gl-lines","GeneralLedgerEntries","Linii contabile","D406_GL_LINE","GridGeneralLedgerEntriesLines",null,"TRANSACTION_SOURCE_ORDINAL"),
 new("gl-tax","GeneralLedgerEntries","Detalii taxe linii contabile","D406_GL_TAX_INFORMATION",null,null,"GL_LINE_SOURCE_ORDINAL"),
 new("sales","SourceDocuments","Vanzari","D406_INVOICE","GridSalesInvoices","SIDE='Sales'",null),
 new("purchases","SourceDocuments","Cumparari","D406_INVOICE","GridPurchaseInvoices","SIDE='Purchase'",null),
 new("invoice-lines","SourceDocuments","Linii facturi","D406_INVOICE_LINE","GridPurchaseInvoicesLine",null,"INVOICE_SOURCE_ORDINAL"),
 new("payments","SourceDocuments","Plati","D406_PAYMENT","GridPayments",null,null),
 new("payment-lines","SourceDocuments","Linii plati","D406_PAYMENT_LINE",null,null,"PAYMENT_SOURCE_ORDINAL"),
 ];
 public static GridSpec Get(string key) => All.SingleOrDefault(x=>x.Key==key) ?? throw new ArgumentException("Unknown grid.");
 public static string? Child(string key) => key switch { "transactions" => "gl-lines", "gl-lines" => "gl-tax", "sales" or "purchases" => "invoice-lines", "payments" => "payment-lines", _ => null };
}