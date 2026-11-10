using System.IO.Compression;
using System.Text;
using System.Xml;

namespace SAFTValidator.Application.Declarations;

/// <summary>
/// Extracts the declaration XML embedded in an ANAF PDF (D300, D390, D394, D112, D100, D207), like the desktop
/// Chilkat_PDF_Extrag step. Scans every PDF stream, inflates FlateDecode data and keeps the first document whose root is a
/// supported declaration; falls back to the declaration element inside an XFA data packet.
/// </summary>
public static class DeclarationPdf
{
    private static readonly string[] Roots = ["declaratie300", "declaratie390", "declaratie394", "declaratieUnica", "declaratie100", "declaratie207"];

    public static bool IsPdf(ReadOnlySpan<byte> content) => content.Length > 4 && content[..5].SequenceEqual("%PDF-"u8);

    public static byte[] ExtractXml(byte[] pdf)
    {
        string? fallback = null;
        foreach (var data in Streams(pdf))
        {
            var text = Decode(data);
            if (text is null || !text.Contains("<", StringComparison.Ordinal)) continue;
            if (RootName(text) is { } root && Roots.Contains(root)) return Encoding.UTF8.GetBytes(text.TrimStart('\uFEFF'));
            fallback ??= Inner(text);
        }
        if (fallback is not null) return Encoding.UTF8.GetBytes(fallback);
        throw new InvalidDataException("PDF-ul nu contine XML-ul unei declaratii (D300, D390, D394, D112, D100, D207).");
    }

    private static IEnumerable<byte[]> Streams(byte[] pdf)
    {
        var marker = "stream"u8.ToArray();
        var end = "endstream"u8.ToArray();
        var i = 0;
        while ((i = IndexOf(pdf, marker, i)) >= 0)
        {
            // Skip "endstream" and keywords that only end with "stream".
            if (i >= 3 && pdf[i - 3] == 'e' && pdf[i - 2] == 'n' && pdf[i - 1] == 'd') { i += marker.Length; continue; }
            var start = i + marker.Length;
            if (start < pdf.Length && pdf[start] == '\r') start++;
            if (start < pdf.Length && pdf[start] == '\n') start++;
            var stop = IndexOf(pdf, end, start);
            if (stop < 0) yield break;
            yield return pdf[start..stop];
            i = stop + end.Length;
        }
    }

    private static string? Decode(byte[] data)
    {
        foreach (var candidate in new[] { Inflate(data), data })
        {
            if (candidate is null || candidate.Length == 0) continue;
            var text = Text(candidate);
            if (text.Contains("<declaratie", StringComparison.Ordinal) || text.Contains(":declaratie", StringComparison.Ordinal)) return text;
        }
        return null;
    }

    private static byte[]? Inflate(byte[] data)
    {
        try
        {
            // zlib header (2 bytes) + deflate body; trailing bytes before "endstream" are tolerated.
            using var input = new MemoryStream(data, 2, Math.Max(0, data.Length - 2));
            using var z = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            z.CopyTo(output);
            return output.ToArray();
        }
        catch (InvalidDataException) { return null; }
        catch (ArgumentException) { return null; }
    }

    private static string Text(byte[] bytes)
    {
        var head = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 200));
        var encoding = head.Contains("ISO-8859-2", StringComparison.OrdinalIgnoreCase) ? Encoding.Latin1 : Encoding.UTF8;
        return encoding.GetString(bytes).TrimEnd('\0', '\r', '\n', ' ');
    }

    private static string? RootName(string xml)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            reader.MoveToContent();
            return reader.LocalName;
        }
        catch (XmlException) { return null; }
    }

    // XFA forms keep the data as <xfa:datasets><xfa:data><declaratie300 ...>...</declaratie300>.
    private static string? Inner(string text)
    {
        foreach (var root in Roots)
        {
            var start = text.IndexOf("<" + root, StringComparison.Ordinal);
            if (start < 0) continue;
            var close = "</" + root + ">";
            var stop = text.IndexOf(close, start, StringComparison.Ordinal);
            string candidate;
            if (stop >= 0) candidate = text[start..(stop + close.Length)];
            else
            {
                var selfClose = text.IndexOf("/>", start, StringComparison.Ordinal);
                if (selfClose < 0) continue;
                candidate = text[start..(selfClose + 2)];
            }
            if (RootName(candidate) == root) return candidate;
        }
        return null;
    }

    private static int IndexOf(byte[] haystack, byte[] needle, int from) =>
        from >= haystack.Length ? -1 : haystack.AsSpan(from).IndexOf(needle) is var i and >= 0 ? from + i : -1;
}
