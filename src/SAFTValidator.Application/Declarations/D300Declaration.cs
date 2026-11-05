using System.Globalization;
using System.Xml;

namespace SAFTValidator.Application.Declarations;

/// <summary>Root attributes of an ANAF declaratie300 XML, as loaded into the desktop D300X cursor.</summary>
public sealed record D300Declaration(string Cui, string Luna, string An, string TipDecont, decimal ProRata, IReadOnlyDictionary<string, decimal> Values)
{
    public decimal this[string attribute] => Values.TryGetValue(attribute, out var v) ? v : 0m;

    public static D300Declaration Parse(Stream xml)
    {
        using var reader = XmlReader.Create(xml, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        reader.MoveToContent();
        if (reader.LocalName != "declaratie300")
            throw new InvalidDataException($"Fisierul nu este D300 (radacina {reader.LocalName}).");
        var text = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var values = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        if (reader.MoveToFirstAttribute())
        {
            do
            {
                text[reader.LocalName] = reader.Value;
                if (decimal.TryParse(reader.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)) values[reader.LocalName] = d;
            } while (reader.MoveToNextAttribute());
        }
        string T(string k) => text.TryGetValue(k, out var v) ? v.Trim() : "";
        // VFP: SUBSTR(STR(VAL(lcLuna)+100,3),2)
        var luna = int.TryParse(T("luna"), out var m) ? m.ToString("00", CultureInfo.InvariantCulture) : "";
        return new(T("cui"), luna, T("an"), T("tip_decont"), values.GetValueOrDefault("pro_rata"), values);
    }
}
