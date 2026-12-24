using SmartPdf;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;

namespace SmartPdf.Tests.Layout;

public sealed class RenderOutputTests
{
    [Fact]
    public void DocumentExtensions_SaveAndWriteTo_EmitIdenticalPdfBytes()
    {
        var doc = new PdfDocument
        {
            Title = "Hello",
            Language = "en",
            Sections = [new() { Content = [new Heading(1, "Hello"), new Paragraph("World")] }],
        };

        var result = doc.Render();
        Assert.True(result.Succeeded);

        using var memory = new MemoryStream();
        doc.WriteTo(memory);
        Assert.Equal(result.Pdf.ToArray(), memory.ToArray());

        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".pdf");
        try
        {
            doc.Save(path);
            Assert.Equal(result.Pdf.ToArray(), File.ReadAllBytes(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SaveAndWriteTo_ThrowPdfRenderException_WhenConformanceFails()
    {
        var invalid = new PdfDocument
        {
            Title = "",
            Language = "en",
            Conformance = [ConformanceProfile.PdfUA1],
            Sections = [new() { Content = [new Paragraph("Missing title")] }],
        };

        var ex = Assert.Throws<PdfRenderException>(() => invalid.WriteTo(new MemoryStream()));
        Assert.NotEmpty(ex.Diagnostics);
        Assert.Contains("SPDF-UA", ex.Message, StringComparison.Ordinal);

        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".pdf");
        Assert.Throws<PdfRenderException>(() => invalid.Save(path));
        Assert.False(File.Exists(path));
    }
}
