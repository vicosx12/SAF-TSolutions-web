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
            "declaratieUnica" => "D112", "declaratie100" => "D100", "declaratie207" => "D207",
            var other => throw new InvalidDataException($"Declaratie nesuportata: {other}."),
        };
        string A(string name) => Attr(root, name);
        // Verificare: D112 uses luna_r/an_r and the first cif="..." in the file; the others luna/an/cui on the root.
        var d112 = kind == "D112";
        var luna = int.TryParse(A(d112 ? "luna_r" : "luna"), out var m) ? m.ToString("00", CultureInfo.InvariantCulture) : "";
        var cui = d112 ? doc.Descendants().SelectMany(e => e.Attributes()).FirstOrDefault(a => a.Name.LocalName == "cif")?.Value.Trim() ?? "" : A("cui");
        return new(kind, cui, luna, A(d112 ? "an_r" : "an"));
    }

    /// <summary>Rows the desktop loads per declaration (D394 op1, D390 operatie, D112 angajatorA, D100 obligatie, D207 benef).</summary>
    public static int RecordCount(XDocument doc, string kind)
    {
        var tag = kind switch { "D394" => "op1", "D390" => "operatie", "D112" or "D112A" => "angajatorA", "D100" => "obligatie", "D207" => "benef", _ => null };
        // D300 is one declaration (root attributes), shown as one record.
        if (kind == "D300") return 1;
        return tag is null ? 0 : doc.Descendants().Count(e => e.Name.LocalName == tag);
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
