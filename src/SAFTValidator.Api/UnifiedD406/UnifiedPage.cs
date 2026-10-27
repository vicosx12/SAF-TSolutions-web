namespace SAFTValidator.Api.UnifiedD406;
public sealed record UnifiedPage(Guid RunId,string Module,string[] Columns,
    List<UnifiedRow> Rows,int TotalFilteredRows,
    Dictionary<string,string> Totals,string? DetailModule,int Skip,int Take);
public sealed record UnifiedTab(string Id,string Label);
public static class UnifiedTabs
{
    public static readonly UnifiedTab[] All = [
        new("header","Antet XML"),
        new("accounts","Conturi"),new("customers","Clienti"),new("suppliers","Furnizori"),
        new("taxes","Taxe"),new("uoms","Unitati de masura"),new("products","Produse"),
        new("ledger","Registru contabil"),new("sales","Facturi vanzari"),
        new("purchases","Facturi achizitii"),new("payments","Plati")];
    public static string Normalize(string? tab) => All.Any(t=>t.Id==tab) ? tab! : "accounts";
}
