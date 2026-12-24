using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Json;

public sealed class AttachmentTests
{
    private static readonly byte[] Xml = Encoding.UTF8.GetBytes("<invoice/>");

    private static readonly RenderOptions Options = new() { DefaultFont = TestFonts.NotoSans };

    [Theory]
    [Spec("CNF-002/R6")]
    [InlineData(ConformanceProfile.PdfA3b)]
    [InlineData(ConformanceProfile.PdfA4)]
    [InlineData(ConformanceProfile.PdfUA2)]
    public void NewProfiles_HaveAJsonForm(ConformanceProfile profile)
    {
        var document = Invoice() with { Conformance = [profile], Attachments = [] };

        var json = SmartPdfJson.ToJson(document);

        Assert.Contains($"\"conformance\":[\"{profile}\"]", json, StringComparison.Ordinal);
        Assert.Equal(document, SmartPdfJson.FromJson(json));
    }

    [Fact]
    [Spec("CNF-002/R6")]
    public void ProfileNames_AreReadInAnyCase()
    {
        var document = SmartPdfJson.FromJson("""{"title":"t","language":"en","conformance":["pdfA3b","pdfA4","pdfUA2"]}""");

        Assert.Equal([ConformanceProfile.PdfA3b, ConformanceProfile.PdfA4, ConformanceProfile.PdfUA2], document.Conformance);
    }

    [Fact]
    [Spec("CNF-002/R6")]
    public void Attachments_HaveAJsonForm()
    {
        var document = Invoice();

        var json = SmartPdfJson.ToJson(document);

        Assert.Contains(
            """
            "attachments":[{"resourceName":"xml","name":"factur-x.xml","mimeType":"text/xml","relationship":"Alternative","description":"Factur-X invoice","modified":"2026-01-31T09:30:00+01:00"}]
            """,
            json,
            StringComparison.Ordinal);
        Assert.Equal(document, SmartPdfJson.FromJson(json));
        Assert.Equal(json, SmartPdfJson.ToJson(SmartPdfJson.FromJson(json)));
    }

    [Theory]
    [Spec("CNF-002/R6")]
    [InlineData("""{"resourceName":"x","name":"a","mimeType":"text/xml"}""")]
    [InlineData("""{"resourceName":"x","name":"a","relationship":"Data"}""")]
    [InlineData("""{"resourceName":"x","mimeType":"text/xml","relationship":"Data"}""")]
    [InlineData("""{"name":"a","mimeType":"text/xml","relationship":"Data"}""")]
    [InlineData("""{"resourceName":"x","name":"a","mimeType":"text/xml","relationship":"Schema"}""")]
    [InlineData("""{"resourceName":"x","name":"a","mimeType":"text/xml","relationship":1}""")]
    [InlineData("""null""")]
    public void IncompleteAttachments_AreInvalidJson(string attachment)
    {
        var json = $$"""{"title":"t","language":"en","attachments":[{{attachment}}]}""";

        Assert.False(SmartPdfJson.TryFromJson(json, out _, out var diagnostic));
        Assert.Equal("SPDF-JSON-001", diagnostic.Code);
        Assert.StartsWith("/attachments/0", diagnostic.Path, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-002/R6")]
    public void CSharpAndJson_RenderTheSameBytes()
    {
        var document = Invoice();

        var fromCSharp = SmartPdfRenderer.Render(document, Options);
        var fromJson = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(document), Options);

        Assert.Empty(fromCSharp.Diagnostics);
        Assert.NotEmpty(fromCSharp.Pdf.ToArray());
        Assert.Equal(fromCSharp.Pdf.ToArray(), fromJson.Pdf.ToArray());
    }

    [Fact]
    [Spec("CNF-002/R1")]
    public void RenderedDocument_EmbedsTheResourceBytes()
    {
        var pdf = SmartPdfRenderer.Render(Invoice(), Options).Pdf;
        var revision = new SmartPdf.Core.Cos.CosRevision(pdf, 0, 0, [], []);
        var file = PdfObjects.Reference(CosText.Latin1(pdf), "EF << /F");

        Assert.Equal(Xml, PdfObjects.Stream(revision, file));
    }

    [Fact]
    [Spec("CNF-002/R5")]
    public void ExternalAttachments_AreDeniedWithoutAResolver()
    {
        var document = Invoice() with { Resources = [new("xml", ResourceSource.External("/etc/passwd"))] };

        var result = SmartPdfRenderer.Render(document, Options);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-ATT-003", "/attachments/0/resourceName"), (diagnostic.Code, diagnostic.Path));
        Assert.Empty(result.Pdf.ToArray());
    }

    [Fact]
    [Spec("CNF-002/R5")]
    public void UnknownResourceNames_AreReported()
    {
        var document = Invoice() with { Resources = [] };

        var diagnostic = Assert.Single(SmartPdfRenderer.Render(document, Options).Diagnostics);

        Assert.Equal("SPDF-ATT-003", diagnostic.Code);
        Assert.Contains("'xml'", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-002/R5")]
    public void IncompatibleProfilesInTheDocument_AreReported()
    {
        var document = Invoice() with { Conformance = [ConformanceProfile.PdfA3b, ConformanceProfile.PdfUA2] };

        var result = SmartPdfRenderer.Render(document, Options);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-CNF-001", "/conformance"), (diagnostic.Code, diagnostic.Path));
        Assert.Empty(result.Pdf.ToArray());
    }

    private static PdfDocument Invoice() => new()
    {
        Title = "Invoice",
        Language = "en",
        Conformance = [ConformanceProfile.PdfA3b],
        Resources = [new("xml", ResourceSource.Inline(Xml))],
        Attachments =
        [
            new Attachment("xml")
            {
                Name = "factur-x.xml",
                MimeType = "text/xml",
                Relationship = AttachmentRelationship.Alternative,
                Description = "Factur-X invoice",
                Modified = new DateTimeOffset(2026, 1, 31, 9, 30, 0, TimeSpan.FromHours(1)),
            },
        ],
        Sections = [new Section { Content = [new Paragraph("Total: 42.00 €")] }],
    };
}
