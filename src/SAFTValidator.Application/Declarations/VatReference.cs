using System.Reflection;
using System.Text.Json;

namespace SAFTValidator.Application.Declarations;

public sealed record SaftTvaCode(string TaxCode, string TTva, bool TIncasare, decimal PTva, string Denumire, bool TInversa = false, bool Servicii = false);
public sealed record TipTvaRow(string XId, string XIdP, string Grupa, string Denumire, bool HasFormula, DateOnly? DeLa, DateOnly? PanaLa);

/// <summary>Desktop reference tables dbf/safttva and dbf/TipTva (see tools/vfp-reference).</summary>
public sealed class VatReference(IReadOnlyList<SaftTvaCode> saftTva, IReadOnlyList<TipTvaRow> tipTva)
{
    public IReadOnlyList<SaftTvaCode> SaftTva { get; } = saftTva;
    public IReadOnlyList<TipTvaRow> TipTva { get; } = tipTva;

    private static readonly Lazy<VatReference> Embedded = new(() => new(Load<SaftTvaCode>("safttva.json"), Load<TipTvaRow>("tiptva.json")));
    public static VatReference Desktop => Embedded.Value;

    private static List<T> Load<T>(string name)
    {
        var asm = typeof(VatReference).Assembly;
        var resource = asm.GetManifestResourceNames().Single(n => n.EndsWith(name, StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(resource)!;
        return JsonSerializer.Deserialize<List<T>>(stream) ?? [];
    }
}
