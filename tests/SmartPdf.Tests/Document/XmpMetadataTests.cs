using System.Text;
using System.Xml.Linq;
using SmartPdf.Core.Document;
using Xunit;

namespace SmartPdf.Tests.Document;

public sealed class XmpMetadataTests
{
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
    private static readonly XNamespace Xmp = "http://ns.adobe.com/xap/1.0/";
    private static readonly XNamespace Pdf = "http://ns.adobe.com/pdf/1.3/";
    private static readonly XNamespace PdfAId = "http://www.aiim.org/pdfa/ns/id/";
    private static readonly XNamespace PdfUaId = "http://www.aiim.org/pdfua/ns/id/";
    private static readonly XNamespace PdfASchema = "http://www.aiim.org/pdfa/ns/schema#";
    private static readonly XNamespace PdfAProperty = "http://www.aiim.org/pdfa/ns/property#";

    [Fact]
    [Spec("CNF-001/R1")]
    public void PdfA_DeclaresPartAndConformanceWithMatchingDublinCore()
    {
        var xmp = Parse(new DocumentBuilder { Title = "Report", Author = "Ada", Language = "en" }, pdfA: true, pdfUA: false);

        Assert.Equal("2", Value(xmp, PdfAId + "part"));
        Assert.Equal("B", Value(xmp, PdfAId + "conformance"));
        Assert.Equal("Report", Value(xmp, Dc + "title"));
        Assert.Equal("Ada", Value(xmp, Dc + "creator"));
        Assert.Equal("en", Value(xmp, Dc + "language"));
        Assert.Equal("SmartPdf", Value(xmp, Pdf + "Producer"));
        Assert.Empty(xmp.Descendants(PdfUaId + "part"));
    }

    [Fact]
    [Spec("CNF-001/R3")]
    public void PdfUA_DeclaresItsPart()
    {
        var xmp = Parse(new DocumentBuilder { Title = "Report" }, pdfA: false, pdfUA: true);

        Assert.Equal("1", Value(xmp, PdfUaId + "part"));
        Assert.Empty(xmp.Descendants(PdfAId + "part"));
        Assert.Empty(xmp.Descendants(PdfASchema + "schema"));
    }

    [Fact]
    [Spec("CNF-001/R1")]
    [Spec("CNF-001/R3")]
    public void Combined_DescribesThePdfUaSchemaForPdfA()
    {
        var xmp = Parse(new DocumentBuilder { Title = "Report" }, pdfA: true, pdfUA: true);

        // PDF/A only allows properties from predefined schemas or ones described in the packet.
        Assert.Equal("pdfuaid", Value(xmp, PdfASchema + "prefix"));
        Assert.Equal(PdfUaId.NamespaceName, Value(xmp, PdfASchema + "namespaceURI"));
        Assert.Equal("part", Value(xmp, PdfAProperty + "name"));
        Assert.Equal("Integer", Value(xmp, PdfAProperty + "valueType"));
        Assert.Equal("internal", Value(xmp, PdfAProperty + "category"));
    }

    [Fact]
    [Spec("CNF-001/R1")]
    public void Text_IsEscapedAndInvalidXmlCharactersAreReplaced()
    {
        var document = new DocumentBuilder { Title = "<R&D> \"Q1\"\0\uD800\uFFFF \U0001D670", CreatorTool = "a<b" };

        var xmp = Parse(document, pdfA: true, pdfUA: false);

        Assert.Equal("<R&D> \"Q1\"\uFFFD\uFFFD\uFFFD \U0001D670", Value(xmp, Dc + "title"));
        Assert.Equal("a<b", Value(xmp, Xmp + "CreatorTool"));
    }

    [Fact]
    [Spec("CNF-001/R1")]
    public void Dates_AppearOnlyWhenProvidedAndKeepTheirOffset()
    {
        var without = Parse(new DocumentBuilder(), pdfA: true, pdfUA: false);
        var with = Parse(
            new DocumentBuilder
            {
                Created = new DateTimeOffset(2026, 1, 31, 9, 30, 15, 250, TimeSpan.FromHours(1)),
                Modified = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero),
            },
            pdfA: true,
            pdfUA: false);

        Assert.Empty(without.Descendants(Xmp + "CreateDate"));
        Assert.Empty(without.Descendants(Xmp + "ModifyDate"));
        Assert.Empty(without.Descendants(Dc + "title"));
        Assert.Equal("2026-01-31T09:30:15+01:00", Value(with, Xmp + "CreateDate"));
        Assert.Equal("2026-02-01T00:00:00+00:00", Value(with, Xmp + "ModifyDate"));
    }

    [Fact]
    [Spec("CNF-001/R1")]
    public void Packet_IsWrappedAndDeterministic()
    {
        var document = new DocumentBuilder { Title = "Report" };
        var first = XmpMetadata.Create(document, new DocumentSettings(PdfA2b: true, PdfUA1: true));

        Assert.Equal(first, XmpMetadata.Create(document, new DocumentSettings(PdfA2b: true, PdfUA1: true)));
        var text = Encoding.UTF8.GetString(first);
        Assert.StartsWith("<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>\n", text, StringComparison.Ordinal);
        Assert.EndsWith("<?xpacket end=\"w\"?>", text, StringComparison.Ordinal);
    }

    private static XDocument Parse(DocumentBuilder document, bool pdfA, bool pdfUA) =>
        XDocument.Parse(Encoding.UTF8.GetString(XmpMetadata.Create(document, new DocumentSettings(pdfA, pdfUA))));

    private static string Value(XDocument xmp, XName name) => Assert.Single(xmp.Descendants(name)).Value.Trim();
}
