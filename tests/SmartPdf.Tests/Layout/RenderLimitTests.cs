using SmartPdf.Core.Fonts;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Core.Text;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class RenderLimitTests
{
    // A page holds 8 lines of 20 pt, so 24 lines are 3 pages.
    private static readonly PdfDocument ThreePages = Doc(Lines("L", 24));

    [Theory]
    [InlineData(3)]
    [InlineData(100)]
    [Spec("LAY-005/R3")]
    public void ADocumentWithinTheLimit_IsRendered(int maxPages)
    {
        var limited = SmartPdfRenderer.Render(ThreePages, Options with { MaxPages = maxPages });

        Assert.Empty(limited.Diagnostics);
        Assert.Equal(3, limited.Layout.Pages.Count);
        Assert.True(limited.Pdf.Span.SequenceEqual(SmartPdfRenderer.Render(ThreePages, Options).Pdf.Span));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [Spec("LAY-005/R3")]
    public void ADocumentOverTheLimit_IsReportedAndNotWritten(int maxPages)
    {
        var result = SmartPdfRenderer.Render(ThreePages, Options with { MaxPages = maxPages });

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-LAY-010", "/sections/0"), (diagnostic.Code, diagnostic.Path));
        Assert.Equal("LAY-005/R3", diagnostic.RequirementId);
        Assert.False(result.Succeeded);
        Assert.True(result.Pdf.IsEmpty);
        Assert.Null(result.Revision);
        Assert.Empty(result.Layout.Pages);
        Assert.Throws<PdfRenderException>(() => result.WriteTo(Stream.Null));
    }

    [Fact]
    [Spec("LAY-005/R3")]
    public void TheLimitCountsThePagesOfAllSections()
    {
        var section = new Section { Page = Page, Content = [new Paragraph("One")] };

        var result = SmartPdfRenderer.Render(Sections(section, section, section), Options with { MaxPages = 2 });

        Assert.Equal([("SPDF-LAY-010", "/sections/2")], result.Problems());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [Spec("LAY-005/R3")]
    public void ALimitBelowOne_IsReported(int maxPages)
    {
        var result = SmartPdfRenderer.Render(Doc(new Paragraph("One")), Options with { MaxPages = maxPages });

        Assert.Equal([("SPDF-LAY-010", "/sections")], result.Problems());
        Assert.True(result.Pdf.IsEmpty);
    }

    [Fact]
    [Spec("LAY-005/R3")]
    public void ACancelledToken_EndsTheRender()
    {
        var options = Options with { CancellationToken = new CancellationToken(canceled: true) };

        Assert.Throws<OperationCanceledException>(() => SmartPdfRenderer.Render(ThreePages, options));
        Assert.Throws<OperationCanceledException>(() => SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(ThreePages), options));
    }

    [Fact]
    [Spec("LAY-005/R3")]
    public void CancellingWhileBlocksAreMeasured_EndsTheRender()
    {
        using var cancellation = new CancellationTokenSource();
        var shaper = new CancellingShaper(cancellation);
        var options = Options with { TextShaper = shaper, CancellationToken = cancellation.Token };
        var document = Doc([.. Enumerable.Range(0, 200).Select(static i => new Paragraph($"Block {i}"))]);

        Assert.Throws<OperationCanceledException>(() => SmartPdfRenderer.Render(document, options));

        // The first paragraph is shaped; none of the others.
        Assert.InRange(shaper.Calls, 1, 10);
    }

    [Fact]
    [Spec("LAY-005/R3")]
    public void CancellingWhileOneLongParagraphIsWrapped_EndsTheRender()
    {
        using var cancellation = new CancellationTokenSource();
        var shaper = new CancellingShaper(cancellation);
        var options = Options with { TextShaper = shaper, CancellationToken = cancellation.Token };
        var document = Doc(Lines("L", 500));

        Assert.Throws<OperationCanceledException>(() => SmartPdfRenderer.Render(document, options));

        Assert.InRange(shaper.Calls, 1, 10);
    }

    [Fact]
    [Spec("LAY-005/R3")]
    public void CancellingWhileTheFileIsAssembled_EndsTheRender()
    {
        // Attachments are read when the pages are already painted.
        using var cancellation = new CancellationTokenSource();
        var document = Doc(new Paragraph("Invoice")) with
        {
            Resources = [new("data", ResourceSource.External("data.xml"))],
            Attachments = [new Attachment("data") { Name = "data.xml", MimeType = "text/xml", Relationship = AttachmentRelationship.Data }],
        };
        var options = Options with
        {
            ResourceResolver = new CancellingResolver(cancellation),
            CancellationToken = cancellation.Token,
        };

        Assert.Throws<OperationCanceledException>(() => SmartPdfRenderer.Render(document, options));
    }

    // Cancels the render when the first text is shaped, and counts the calls.
    private sealed class CancellingShaper(CancellationTokenSource cancellation) : ITextShaper
    {
        private readonly OpenTypeTextShaper _inner = new();

        internal int Calls { get; private set; }

        public GlyphRun Shape(string text, TrueTypeFont font, ShapingOptions? options = null)
        {
            Calls++;
            cancellation.Cancel();
            return _inner.Shape(text, font, options);
        }
    }

    private sealed class CancellingResolver(CancellationTokenSource cancellation) : IResourceResolver
    {
        public ReadOnlyMemory<byte>? Resolve(string name, ExternalResource resource)
        {
            cancellation.Cancel();
            return "<data/>"u8.ToArray();
        }
    }
}
