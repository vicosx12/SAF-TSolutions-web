using System.Globalization;
using System.Text.Json;
namespace SAFTValidator.Api.AccountsParity;

public sealed record PlanAccount(string CONT, string DENUMIRE, int CSA, int APB, bool IMPLICIT, bool SCUA);
public sealed class AccountView
{
    public string Key { get; set; } = "";
    public string AccountID { get; set; } = "";
    public string StandardID { get; set; } = "";
    public string AccountDescription { get; set; } = "";
    public string Description { get; set; } = "";
    public string AccountType { get; set; } = "";
    public string? AccountCreationDate { get; set; }
    public long? NID { get; set; }
    public bool eSintetic { get; set; }
    public bool eAnalitic { get; set; }
    public bool SCUA { get; set; }
    public bool LipsaCont { get; set; }
    public string Explicatie { get; set; } = "";
    public string Origin { get; set; } = "raw";
    public string ExplanationBeforePropagation { get; set; } = "";
    public bool ExplanationComplete { get; set; }
    public List<string> ExplanationTrace { get; } = [];
    public Dictionary<string, decimal?> Amounts { get; set; } = AccountsCalculator.Fields.ToDictionary(x => x, _ => (decimal?)0m);
    public object? Cell(string field) => Amounts.TryGetValue(field, out var v) ? v : field switch {
        "AccountID" => AccountID, "StandardID" => StandardID, "Description" => Description,
        "AccountType" => AccountType, "AccountCreationDate" => AccountCreationDate,
        "NID" => NID, "eSintetic" => eSintetic, "Explicatie" => Explicatie, _ => null };
}
public sealed record AccountMovement(string AccountID, decimal RCD, decimal RCC,
    decimal FCD, decimal FCC, decimal PCD, decimal PCC);
public sealed record AccountsFilter(int Classes = 0, bool OnlyBalances = false,
    bool OnlyExtras = false, bool OnlyDifferences = false, bool OnlyIncorrect = false,
    bool TotalSynthetic = false, string Search = "");
public sealed record AccountsResult(Guid RunId, string FileSha256, string PlanSha256,
    AccountsFilter Filter, int RawCount, IReadOnlyList<AccountView> Rows,
    Dictionary<string, decimal?> Footer, Dictionary<string, decimal?> Summary,
    int KnownErrorRows, bool ErrorsComplete, string[] Gaps);

public static class AccountsCalculator
{
    public static readonly string[] Fields = ["SID","SIC","RCD","RCC","SFD","SFC","NCD","NCC","PCD","PCC","FCD","FCC","DCD","DCC"];
    private static readonly PlanAccount[] Plan = JsonSerializer.Deserialize<PlanAccount[]>(PlanContData.Json)!;
    public static PlanAccount? Exact(string id) => Plan.FirstOrDefault(p => p.CONT == id.Trim(' '));
    public static PlanAccount? Implicit(string id)
    {
        id = id.Trim(' ');
        for (int n = id.Length; n > 0; n--)
        {
            var p = Exact(id[..n]);
            if (p?.IMPLICIT == true) return p;
        }
        return null;
    }
    public static string TypeOf(int apb) => apb switch { 1 => "Activ", 2 => "Pasiv", 3 => "Bifunctional", _ => "" };
    public static decimal GetSold(string type, string field, decimal debit, decimal credit)
    {
        bool d = field is "SID" or "SFD";
        if (field is not ("SID" or "SIC" or "SFD" or "SFC")) throw new ArgumentException("Sold field", nameof(field));
        return type switch {
            "Activ" => d ? debit-credit : 0m,
            "Pasiv" => d ? 0m : credit-debit,
            "Bifunctional" => Math.Max(d ? debit-credit : credit-debit, 0m), _ => 0m };
    }
    public static decimal Required(AccountView r, string f) => r.Amounts[f]
        ?? throw new InvalidOperationException("Camp necunoscut: " + f);
    public static Dictionary<string, decimal?> Sum(IEnumerable<AccountView> rows)
    {
        var a = rows.ToArray();
        return Fields.ToDictionary(f => f, f => a.Any(r => !r.Amounts[f].HasValue)
            ? (decimal?)null : a.Sum(r => r.Amounts[f]!.Value));
    }
    public static List<AccountView> Calculate(List<AccountView> rows,
        IReadOnlyList<AccountMovement> movements, bool totalSynthetic)
    {
        // Input rows are request-local. Raw Firebird records are never updated.
        var groups = rows.GroupBy(r => r.AccountID, StringComparer.Ordinal).ToArray();
        var movementMap = movements.ToDictionary(m => m.AccountID, StringComparer.Ordinal);
        foreach (var r in rows) { r.eSintetic = false; r.eAnalitic = true; }
        foreach (var g in groups)
        {
            var totals = Sum(g);
            AccountView target;
            if (g.Count() == 1) { target = g.First(); target.eAnalitic = false; }
            else {
                target = new() { Key = "multiplu:"+g.Key, AccountID=g.Key, StandardID="#Multiplu",
                    eSintetic=true, eAnalitic=false, Origin="derived:Multiplu", NID=0, AccountCreationDate="" };
                foreach (var f in new[] {"SID","SIC","SFD","SFC"}) target.Amounts[f]=totals[f];
                rows.Add(target);
            }
            if (movementMap.TryGetValue(g.Key, out var m)) {
                target.Amounts["RCD"]=m.RCD; target.Amounts["RCC"]=m.RCC;
                target.Amounts["FCD"]=m.FCD; target.Amounts["FCC"]=m.FCC;
                target.Amounts["PCD"]=m.PCD; target.Amounts["PCC"]=m.PCC;
            }
        }
        foreach (var r in rows) {
            var p=Exact(r.AccountID);
            if (p?.CSA == 2) r.eSintetic=true;
            if (p?.CSA == 3) r.eAnalitic=true;
            r.SCUA=p?.SCUA == true;
        }
        if (totalSynthetic) {
            Rollup(rows, 4);
            Rollup(rows, 3);
        }
        foreach (var r in rows) {
            var p=Implicit(r.AccountID);
            if (r.AccountType.Trim(' ').Length == 0) r.AccountType=TypeOf(p?.APB ?? 0);
            r.Description=p?.DENUMIRE ?? "";
            if (r.AccountDescription.Length > 0 && !r.eSintetic && !r.eAnalitic)
                r.Description=r.AccountDescription;
            CalculateDifference(r);
            // Other desktop pipelines may populate NCD/NCC. Do not manufacture zeros.
            r.Amounts["NCD"]=null; r.Amounts["NCC"]=null;
            r.ExplanationBeforePropagation=r.Explicatie;
        }
        return rows.OrderBy(r=>r.AccountID,StringComparer.Ordinal)
            .ThenBy(r=>r.StandardID,StringComparer.Ordinal).ThenBy(r=>r.Key,StringComparer.Ordinal).ToList();
    }
    private static void Rollup(List<AccountView> rows, int length)
    {
        var groups=rows.Where(r=>!r.eSintetic).GroupBy(r=>r.AccountID[..Math.Min(length,r.AccountID.Length)],StringComparer.Ordinal)
            .Select(g=>(Id:g.Key,Totals:Sum(g))).ToArray();
        foreach (var g in groups) {
            // VFP SEEK selects first index match, not any synthetic match.
            var existing=rows.Where(r=>r.AccountID==g.Id).OrderBy(r=>r.StandardID,StringComparer.Ordinal).FirstOrDefault();
            string type=Exact(g.Id) is { } p ? (p.APB==1 ? "Activ" : p.APB==2 ? "Pasiv" : "Bifunctional") : "";
            if (existing?.eSintetic == true) {
                existing.Amounts["RCD"]+=g.Totals["RCD"]; existing.Amounts["RCC"]+=g.Totals["RCC"];
                if (length==3) NormalizeSequential(existing,type);
            } else if (length==3) {
                var r=new AccountView { Key="sintetic3:"+g.Id,AccountID=g.Id,StandardID="#Sintetice3",
                    AccountType=type,eSintetic=true,Origin="derived:Sintetice3",NID=0,AccountCreationDate="" };
                foreach(var f in new[]{"SID","SIC","SFD","SFC"})
                    r.Amounts[f]=GetSold(type,f,g.Totals[f.StartsWith("SI")?"SID":"SFD"]!.Value,g.Totals[f.StartsWith("SI")?"SIC":"SFC"]!.Value);
                r.Amounts["RCD"]=g.Totals["RCD"];r.Amounts["RCC"]=g.Totals["RCC"];rows.Add(r);
            }
        }
    }
    private static void NormalizeSequential(AccountView r,string type)
    {
        // Preserve assignment order in the VFP REPLACE; runtime verification is still required.
        foreach(var f in new[]{"SID","SIC","SFD","SFC"})
            r.Amounts[f]=GetSold(type,f,Required(r,f.StartsWith("SI")?"SID":"SFD"),Required(r,f.StartsWith("SI")?"SIC":"SFC"));
    }
    public static void CalculateDifference(AccountView r)
    {
        r.Amounts["DCD"]=0m;r.Amounts["DCC"]=0m;
        if (!r.eAnalitic) {
            decimal delta=Required(r,"SID")-Required(r,"SIC")+Required(r,"RCD")-Required(r,"RCC")-Required(r,"SFD")+Required(r,"SFC");
            if (r.AccountType=="Activ") r.Amounts["DCD"]=delta;
            if (r.AccountType=="Pasiv") r.Amounts["DCC"]=-delta;
            if (r.AccountType=="Bifunctional") { r.Amounts["DCD"]=Math.Max(delta,0m);r.Amounts["DCC"]=Math.Max(-delta,0m); }
        }
        if (StringComparer.Ordinal.Compare(r.AccountID,"8")>=0) {r.Amounts["DCD"]=0m;r.Amounts["DCC"]=0m;}
        if (Required(r,"DCD")!=0m) r.Explicatie+="#DCD";
        if (Required(r,"DCC")!=0m) r.Explicatie+="#DCC";
    }
    public static bool Matches(AccountView r,AccountsFilter f)
    {
        if (f.Classes==7 && StringComparer.Ordinal.Compare(r.AccountID,"8")>=0) return false;
        if (f.Classes==8 && StringComparer.Ordinal.Compare(r.AccountID,"8")<0) return false;
        if (f.OnlyBalances && new[]{"SID","SIC","SFD","SFC"}.All(x=>Required(r,x)==0m)) return false;
        if (f.OnlyExtras) throw new InvalidOperationException("NumaiPlusuri blocat: NCD/NCC neportate.");
        if (f.OnlyDifferences && Required(r,"DCD")==0m && Required(r,"DCC")==0m) return false;
        if (f.OnlyIncorrect && r.Explicatie.Trim(' ').Length==0) return false;
        if (f.Search.Length>0 && !(r.AccountID.Contains(f.Search,StringComparison.OrdinalIgnoreCase) ||
            r.StandardID.Contains(f.Search,StringComparison.OrdinalIgnoreCase) || r.Description.Contains(f.Search,StringComparison.OrdinalIgnoreCase))) return false;
        return true;
    }
}
