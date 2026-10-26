using System.Xml.Linq;
namespace SAFTValidator.Api.AccountsParity;

public sealed class AccountExplanationContext
{
    public HashSet<string> MissingCustomers { get; } = new(StringComparer.Ordinal);
    public HashSet<string> MissingSuppliers { get; } = new(StringComparer.Ordinal);
    public HashSet<string> CustomersWithExplanation { get; } = new(StringComparer.Ordinal);
    public HashSet<string> SuppliersWithExplanation { get; } = new(StringComparer.Ordinal);
    // The legacy #Dubluri UPDATE reads an implicitly selected Customers/Suppliers record.
    // Only a verified desktop snapshot may resolve that value, not a guessed JOIN.
    public Dictionary<string,string> CustomerDuplicateReplacement { get; } = new(StringComparer.Ordinal);
    public Dictionary<string,string> SupplierDuplicateReplacement { get; } = new(StringComparer.Ordinal);
    public bool Complete { get; init; }
}
public static class DesktopAccountRules
{
    // Start(loCopil,...,i+1), then loTabela.NID=lnACata, then INSERT SELECT NID FROM Account.
    // This is the DOM profile, not the raw persistence SOURCE_ORDINAL or a SQL ROW_NUMBER.
    public static long DomSiblingNid(XElement account)
    {
        if(account.Parent is null) throw new ArgumentException("Account fara parinte XML.");
        return checked(account.ElementsBeforeSelf().LongCount()+1L);
    }
    public static string Field50(string value) => value.Length<=50 ? value : value[..50];
    private static void Append(AccountView row,string token)
    {
        row.Explicatie=Field50(row.Explicatie.Trim(' ')+token);
        row.ExplanationTrace.Add(token);
    }
    public static void ApplyExplanation(AccountView row,AccountExplanationContext context)
    {
        row.ExplanationTrace.Clear();
        row.Explicatie=Field50(row.ExplanationBeforePropagation);
        if(row.Explicatie.Length>0)row.ExplanationTrace.Add("calcule:"+row.Explicatie);
        if(StringComparer.Ordinal.Compare(row.AccountID,"8")>=0 &&
            (AccountsCalculator.Required(row,"RCD")!=0m || AccountsCalculator.Required(row,"RCC")!=0m)) Append(row,"#Clasa8");
        if(row.LipsaCont)Append(row,"#Cont");
        bool customer=context.MissingCustomers.Contains(row.AccountID), supplier=context.MissingSuppliers.Contains(row.AccountID);
        if(customer || supplier)Append(row,"#Analitice");
        if(customer)Append(row,"#Customer");
        if(supplier)Append(row,"#Supplier");
        if(context.CustomersWithExplanation.Contains(row.AccountID))Append(row,"#Customers");
        if(context.SuppliersWithExplanation.Contains(row.AccountID))Append(row,"#Suppliers");
        if(context.CustomerDuplicateReplacement.TryGetValue(row.AccountID,out var ce)) {
            row.Explicatie=Field50(ce.Trim(' ')+"#Dubluri");row.ExplanationTrace.Add("overwrite:Customers+#Dubluri");
        }
        if(context.SupplierDuplicateReplacement.TryGetValue(row.AccountID,out var se)) {
            row.Explicatie=Field50(se.Trim(' ')+"#Dubluri");row.ExplanationTrace.Add("overwrite:Suppliers+#Dubluri");
        }
        row.ExplanationComplete=context.Complete;
    }
    public static AccountExplanationContext PartialContext(XDocument doc,IReadOnlyList<AccountView> accounts)
    {
        var result=new AccountExplanationContext { Complete=false };
        var ns=doc.Root!.Name.Namespace;
        string T(XElement e,string n)=>e.Element(ns+n)?.Value.Trim(' ')??"";
        var master=doc.Root.Element(ns+"MasterFiles");
        var customers=master?.Element(ns+"Customers")?.Elements(ns+"Customer").ToArray()??[];
        var suppliers=master?.Element(ns+"Suppliers")?.Elements(ns+"Supplier").ToArray()??[];
        var cp=customers.Select(p=>(Account:T(p,"AccountID"),Party:T(p,"CustomerID"))).ToHashSet();
        var sp=suppliers.Select(p=>(Account:T(p,"AccountID"),Party:T(p,"SupplierID"))).ToHashSet();
        var customerAccounts=cp.Select(p=>p.Account).ToHashSet(StringComparer.Ordinal);
        var supplierAccounts=sp.Select(p=>p.Account).ToHashSet(StringComparer.Ordinal);
        foreach(var line in doc.Root.Element(ns+"GeneralLedgerEntries")?.Descendants(ns+"TransactionLine")??[]) {
            var id=T(line,"AccountID");
            // GeneralLedgerAccounts.FC: Customers first, Suppliers overwrite second.
            bool isSupplier=supplierAccounts.Contains(id),isCustomer=!isSupplier && customerAccounts.Contains(id);
            if(isCustomer && !cp.Contains((id,T(line,"CustomerID")) )) result.MissingCustomers.Add(id);
            if(isSupplier && !sp.Contains((id,T(line,"SupplierID")) )) result.MissingSuppliers.Add(id);
        }
        // Missing parties inserted by Journal have a #Customer/#Supplier explanation later.
        result.CustomersWithExplanation.UnionWith(result.MissingCustomers);
        result.SuppliersWithExplanation.UnionWith(result.MissingSuppliers);
        // Other propagation requires the full partner pipeline, not an assumption of no errors.
        return result;
    }
    public static void ApplyVerifiedNoteTotals(AccountView row,decimal debit,decimal credit)
    {
        // Adapter hook only. No caller substitutes RCD/RCC or assumes zero for missing notes.
        row.Amounts["NCD"]=debit;row.Amounts["NCC"]=credit;
    }
}
