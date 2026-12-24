using SmartPdf;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Diagnostics;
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

    [Fact]
    public void SaveAndWriteTo_ThrowPdfRenderException_WhenAnImageIsMissing()
    {
        var incomplete = new PdfDocument
        {
            Title = "Letter",
            Language = "en",
            Sections = [new() { Content = [new Paragraph("Kind regards"), new Image("signature") { Alt = "Signature" }] }],
        };
        var result = incomplete.Render();

        // The partial file stays readable for previews and debugging.
        Assert.False(result.Succeeded);
        Assert.False(result.Pdf.IsEmpty);

        using var memory = new MemoryStream();
        Assert.Throws<PdfRenderException>(() => result.WriteTo(memory));
        Assert.Throws<PdfRenderException>(() => incomplete.WriteTo(memory));
        Assert.Equal(0, memory.Length);

        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".pdf");
        try
        {
            File.WriteAllText(path, "previous");
            var exception = Assert.Throws<PdfRenderException>(() => result.Save(path));
            Assert.Throws<PdfRenderException>(() => incomplete.Save(path));
            Assert.Equal("previous", File.ReadAllText(path));
            Assert.Contains(result.Diagnostics, static d => d.Severity == DiagnosticSeverity.Error);
            Assert.Equal(result.Diagnostics, exception.Diagnostics);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RenderResult_CannotBeConstructedByCallers() => Assert.Empty(typeof(RenderResult).GetConstructors());
}
