namespace SAFTValidator.Api.D406Ui;

// Mirrors the page frames of the VFP form saft2_declaratie.scx (captions and PageOrder).
// Key is the catalog grid shown on the page; null marks a desktop page not yet ported.
public sealed record DesktopPage(string Caption, string? Key, IReadOnlyList<DesktopPage> Children)
{
    public DesktopPage(string caption, string? key) : this(caption, key, []) { }
    public string Path(DesktopPage? parent) => parent is null ? Caption : $"{parent.Caption}/{Caption}";
}

public static class D406DesktopLayout
{
    public static readonly IReadOnlyList<DesktopPage> Top =
    [
        new("D406", "header"),
        new("MasterFiles", null,
        [
            new("GeneralLedgerAccounts", "accounts"),
            new("Customers", "customers"),
            new("Suppliers", "suppliers"),
            new("TaxTable", "tax"),
            new("UOMTable", "uom"),
            new("AnalysisTypeTable", null),
            new("MovementTypeTable", null),
            new("Products", "products"),
            new("PhysicalStock", null),
            new("Owners", null),
            new("Assets", null),
        ]),
        new("GeneralLedgerEntries", "transactions"),
        new("SourceDocuments", null,
        [
            new("SalesInvoices", "sales"),
            new("PurchaseInvoices", "purchases"),
            new("Payments", "payments"),
            new("MovementOfGoods", null),
            new("AssetTransactions", null),
        ]),
        new("Correlations", null,
        [
            new("D394", null),
            new("D390", null),
            new("D300", null),
            new("D207", null),
            new("D100", null),
            new("D112", null),
            new("Fisa ANAF", null),
        ]),
        new("Settings", null),
    ];

    // Detail grids live inside their owner page, as in the desktop form.
    public static string OwnerKey(string key, string? origin) => key switch
    {
        "gl-lines" or "gl-tax" => "transactions",
        "invoice-lines" => origin == "purchases" ? "purchases" : "sales",
        "payment-lines" => "payments",
        _ => key,
    };

    public static (DesktopPage Top, DesktopPage? Sub) Active(string key, string? origin, string? section)
    {
        foreach (var top in Top)
        {
            if (section is null && top.Key == OwnerKey(key, origin)) return (top, null);
            if (section == top.Caption) return (top, null);
            foreach (var sub in top.Children)
            {
                if (section is null ? sub.Key == OwnerKey(key, origin) : section == sub.Path(top)) return (top, sub);
            }
        }
        return (Top[0], null);
    }

    /// <summary>Desktop pages without a raw catalog grid that already have a dedicated web panel.</summary>
    public static readonly HashSet<string> ImplementedSections =
    [
        "MasterFiles/AnalysisTypeTable", "MasterFiles/MovementTypeTable", "MasterFiles/PhysicalStock", "MasterFiles/Owners", "MasterFiles/Assets",
        "Correlations/D394", "Correlations/D390", "Correlations/D300", "Correlations/D112",
        "SourceDocuments/MovementOfGoods", "SourceDocuments/AssetTransactions", "Settings",
    ];

    public static bool IsKnownSection(string section) =>
        Top.Any(t => t.Key is null && t.Children.Count == 0 && t.Caption == section) ||
        Top.Any(t => t.Children.Any(s => s.Key is null && s.Path(t) == section));
}
