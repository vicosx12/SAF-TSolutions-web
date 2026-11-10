using System.IO.Compression;
using System.Text;
using SAFTValidator.Application.Declarations;

public class DeclarationPdfTests
{
    private const string D300 = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><declaratie300 xmlns=\"mfp:anaf:dgti:d300:declaratie:v9\" luna=\"9\" an=\"2026\" cui=\"9602646\" R9_1=\"1000\" R9_2=\"190\"/>";

    private static byte[] Zlib(string text)
    {
        using var ms = new MemoryStream();
        ms.Write([0x78, 0x9C]);
        using (var d = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true)) d.Write(Encoding.UTF8.GetBytes(text));
        ms.Write([0, 0, 0, 0]); // adler32 placeholder, ignored by the extractor
        return ms.ToArray();
    }

    private static byte[] Pdf(params byte[][] streams)
    {
        using var ms = new MemoryStream();
        void W(string s) => ms.Write(Encoding.ASCII.GetBytes(s));
        W("%PDF-1.7\n1 0 obj << /Length 10 >>\nstream\nBT /F1 12 Tf (Hello) Tj ET\nendstream\nendobj\n");
        var n = 2;
        foreach (var s in streams)
        {
            W($"{n++} 0 obj << /Type /EmbeddedFile /Filter /FlateDecode /Length {s.Length} >>\nstream\r\n");
            ms.Write(s);
            W("\nendstream\nendobj\n");
        }
        W("%%EOF");
        return ms.ToArray();
    }

    [Fact]
    public void Extracts_embedded_declaration_xml()
    {
        var pdf = Pdf(Zlib("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"/>"), Zlib(D300));
        Assert.True(DeclarationPdf.IsPdf(pdf));
        var xml = DeclarationPdf.ExtractXml(pdf);
        var header = DeclarationXml.Header(DeclarationXml.Load(new MemoryStream(xml)));
        Assert.Equal(("D300", "9602646", "09", "2026"), (header.Kind, header.Cui, header.Luna, header.An));
    }

    [Fact]
    public void Falls_back_to_xfa_data_packet()
    {
        var xfa = "<xfa:datasets xmlns:xfa=\"http://www.xfa.org/schema/xfa-data/1.0/\"><xfa:data>" +
                  "<declaratie394 luna=\"9\" an=\"2026\" cui=\"9602646\"><op1 tip=\"L\" tip_partener=\"1\" cota=\"19\" cuiP=\"1\" baza=\"1\" tva=\"1\"/></declaratie394>" +
                  "</xfa:data></xfa:datasets>";
        var xml = DeclarationPdf.ExtractXml(Pdf(Zlib(xfa)));
        var doc = DeclarationXml.Load(new MemoryStream(xml));
        Assert.Equal("D394", DeclarationXml.Header(doc).Kind);
        Assert.Single(DeclarationXml.D394(doc));
    }

    [Fact]
    public void Pdf_without_declaration_is_rejected()
    {
        Assert.Throws<InvalidDataException>(() => DeclarationPdf.ExtractXml(Pdf(Zlib("<other/>"))));
    }
}
