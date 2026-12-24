using System.Text;
using System.Xml.Linq;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.Document;

public sealed class FacturXTests
{
    private static readonly XNamespace Fx = "urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#";
    private static readonly XNamespace Schema = "http://www.aiim.org/pdfa/ns/schema#";
    private static readonly XNamespace Property = "http://www.aiim.org/pdfa/ns/property#";

    [Theory]
    [Spec("DOC-003/R4")]
    [InlineData(FacturXConformanceLevel.Minimum, "MINIMUM")]
    [InlineData(FacturXConformanceLevel.BasicWL, "BASIC WL")]
    [InlineData(FacturXConformanceLevel.Basic, "BASIC")]
    [InlineData(FacturXConformanceLevel.EN16931, "EN 16931")]
    [InlineData(FacturXConformanceLevel.Extended, "EXTENDED")]
    [InlineData(FacturXConformanceLevel.XRechnung, "XRECHNUNG")]
    public void Xmp_IdentifiesTheInvoice(FacturXConformanceLevel level, string expected)
    {
        var xmp = Xmp(Invoice() with { FacturX = new FacturXMetadata { ConformanceLevel = level } });

        Assert.Equal("INVOICE", xmp.Descendants(Fx + "DocumentType").Single().Value);
        Assert.Equal("factur-x.xml", xmp.Descendants(Fx + "DocumentFileName").Single().Value);
        Assert.Equal("1.0", xmp.Descendants(Fx + "Version").Single().Value);
        Assert.Equal(expected, xmp.Descendants(Fx + "ConformanceLevel").Single().Value);
    }

    [Fact]
    [Spec("DOC-003/R4")]
    public void Xmp_DescribesTheExtensionSchemaNextToPdfUA()
    {
        var xmp = Xmp(Invoice() with { Conformance = [ConformanceProfile.PdfA3b, ConformanceProfile.PdfUA1] });

        Assert.Equal(
            [("pdfuaid", "http://www.aiim.org/pdfua/ns/id/"), ("fx", Fx.NamespaceName)],
            xmp.Descendants(Schema + "prefix").Select(p => (p.Value, p.Parent!.Element(Schema + "namespaceURI")!.Value)));
        var schema = xmp.Descendants(Schema + "prefix").Single(p => p.Value == "fx").Parent!;
        Assert.Equal(
            ["DocumentFileName:Text:external", "DocumentType:Text:external", "Version:Text:external", "ConformanceLevel:Text:external"],
            schema.Descendants(Property + "name").Select(n =>
                $"{n.Value}:{n.Parent!.Element(Property + "valueType")!.Value}:{n.Parent.Element(Property + "category")!.Value}"));
        Assert.All(schema.Descendants(Property + "description"), static d => Assert.NotEqual(string.Empty, d.Value));
    }

    [Fact]
    [Spec("DOC-003/R4")]
    public void DocumentsWithoutFacturX_DoNotMentionIt()
    {
        var result = Render(Invoice() with { FacturX = null });

        Assert.DoesNotContain("factur-x:pdfa", CosText.Latin1(result.Pdf), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-003/R4")]
    public void WithoutPdfA3b_IsReported()
    {
        var result = Render(Invoice() with { Conformance = [] });

        Assert.Equal([("SPDF-FX-001", "/facturX")], result.Problems());
        Assert.Empty(result.Pdf.ToArray());
    }

    [Fact]
    [Spec("DOC-003/R4")]
    public void WithoutTheAttachment_IsReported()
    {
        var other = Invoice() with { FacturX = new FacturXMetadata { ConformanceLevel = FacturXConformanceLevel.Basic, DocumentFileName = "other.xml" } };

        Assert.Equal([("SPDF-FX-002", "/facturX/documentFileName")], Render(other).Problems());
        Assert.Equal([("SPDF-FX-002", "/facturX/documentFileName")], Render(Invoice() with { Attachments = [] }).Problems());
    }

    [Fact]
    [Spec("DOC-003/R4")]
    public void UnusableValues_AreReported()
    {
        var invoice = Invoice();
        var metadata = invoice.FacturX!;
        var attachment = invoice.Attachments[0];
        (PdfDocument Document, string Path)[] cases =
        [
            (invoice with { FacturX = metadata with { Version = " " } }, "/facturX/version"),
            (invoice with { FacturX = metadata with { DocumentType = "" } }, "/facturX/documentType"),
            (invoice with { FacturX = metadata with { ConformanceLevel = (FacturXConformanceLevel)99 } }, "/facturX/conformanceLevel"),
            (invoice with { Attachments = [attachment with { MimeType = "text/plain" }] }, "/attachments/0/mimeType"),
            (invoice with { Attachments = [attachment with { Relationship = AttachmentRelationship.Supplement }] }, "/attachments/0/relationship"),
        ];

        foreach (var (document, path) in cases)
        {
            Assert.Equal([("SPDF-FX-003", path)], Render(document).Problems());
        }
    }

    internal static PdfDocument Invoice() => new()
    {
        Title = "Invoice",
        Language = "en",
        Conformance = [ConformanceProfile.PdfA3b],
        FacturX = new FacturXMetadata { ConformanceLevel = FacturXConformanceLevel.EN16931 },
        Resources = [new("xml", ResourceSource.Inline(Encoding.UTF8.GetBytes("<invoice/>")))],
        Attachments =
        [
            new Attachment("xml") { Name = "factur-x.xml", MimeType = "text/xml", Relationship = AttachmentRelationship.Alternative },
        ],
        Sections = [new Section { Content = [new Paragraph("Total: 42.00 €")] }],
    };

    private static RenderResult Render(PdfDocument document) => SmartPdfRenderer.Render(document, LayoutDocuments.Options);

    private static XDocument Xmp(PdfDocument document)
    {
        var result = Render(document);
        Assert.Empty(result.Diagnostics);
        var bytes = result.Pdf.ToArray();
        var start = bytes.AsSpan().IndexOf("<x:xmpmeta"u8);
        var end = bytes.AsSpan().IndexOf("</x:xmpmeta>"u8) + "</x:xmpmeta>".Length;
        return XDocument.Parse(Encoding.UTF8.GetString(bytes, start, end - start));
    }
}
