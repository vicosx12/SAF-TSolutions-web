using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace SAFTValidator.Application.Declarations;

public sealed record DeclarationHeader(string Kind, string Cui, string Luna, string An);
public sealed record D394Op1(string Tip, string TipPartener, decimal Cota, string Cod, string Denumire, long NrFact, decimal Baza, decimal Tva, string Tara, string Judet, string TipDocument);
public sealed record D390Operatie(string Tip, string Tara, string Cod, string Denumire, decimal Baza);

/// <summary>Reads ANAF declaratie394 (op1) and declaratie390 (operatie) like desktop Verificare/Start.</summary>
public static class DeclarationXml
{
    public static XDocument Load(Stream xml)
    {
        using var reader = XmlReader.Create(xml, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(reader);
    }

    public static DeclarationHeader Header(XDocument doc)
    {
        var root = doc.Root ?? throw new InvalidDataException("XML gol.");
        var kind = root.Name.LocalName switch
        {
            "declaratie300" => "D300", "declaratie394" => "D394", "declaratie390" => "D390",
            var other => throw new InvalidDataException($"Declaratie nesuportata: {other}."),
        };
        string A(string name) => Attr(root, name);
        var luna = int.TryParse(A("luna"), out var m) ? m.ToString("00", CultureInfo.InvariantCulture) : "";
        return new(kind, A("cui"), luna, A("an"));
    }

    public static IReadOnlyList<D394Op1> D394(XDocument doc) =>
        doc.Descendants().Where(e => e.Name.LocalName == "op1").Select(e => new D394Op1(
            Attr(e, "tip"), Attr(e, "tip_partener"), Num(e, "cota"), Attr(e, "cuiP"), Attr(e, "denP"), (long)Num(e, "nrFact"),
            Num(e, "baza"), Num(e, "tva"), Attr(e, "taraP"), Attr(e, "judP"), Attr(e, "tip_document"))).ToList();

    public static IReadOnlyList<D390Operatie> D390(XDocument doc) =>
        doc.Descendants().Where(e => e.Name.LocalName == "operatie").Select(e => new D390Operatie(
            Attr(e, "tip"), Attr(e, "tara"), Attr(e, "codO"), Attr(e, "denO"), Num(e, "baza"))).ToList();

    private static string Attr(XElement e, string name) =>
        e.Attributes().FirstOrDefault(a => a.Name.LocalName == name)?.Value.Trim() ?? "";
    // VFP VAL(): unparsable text becomes 0.
    private static decimal Num(XElement e, string name) =>
        decimal.TryParse(Attr(e, name), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0m;
}
