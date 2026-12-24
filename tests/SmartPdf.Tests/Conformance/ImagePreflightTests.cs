using SmartPdf.Core.Conformance;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;
using SmartPdf.Core.Imaging;
using SmartPdf.Tests.Imaging;
using Xunit;

namespace SmartPdf.Tests.Conformance;

public sealed class ImagePreflightTests
{
    [Theory]
    [InlineData(ConformanceProfile.PdfA2b)]
    [InlineData(ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1)]
    [Spec("IMG-001/R4")]
    public void CmykWithoutAProfile_IsAPdfAError(ConformanceProfile profile)
    {
        var result = ConformanceRenderer.Render(Document(Cmyk()), profile);

        Assert.Null(result.Pdf);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-IMG-001", DiagnosticSeverity.Error), (diagnostic.Code, diagnostic.Severity));
        Assert.Equal("/pages/0/content/0", diagnostic.Path);
        Assert.Equal("IMG-001/R4", diagnostic.RequirementId);
        Assert.NotNull(diagnostic.FixHint);
    }

    [Theory]
    [InlineData(ConformanceProfile.None)]
    [InlineData(ConformanceProfile.PdfUA1)]
    [Spec("IMG-001/R4")]
    public void CmykWithoutAProfile_IsAllowedOutsidePdfA(ConformanceProfile profile) =>
        Assert.Empty(ConformanceRenderer.Render(Document(Cmyk()), profile).Diagnostics);

    [Fact]
    [Spec("IMG-001/R4")]
    public void CmykWithAProfile_PassesPdfA()
    {
        var image = Cmyk(iccProfile: TestIcc.Cmyk);

        Assert.Empty(ConformanceRenderer.Render(Document(image), ConformanceProfile.PdfA2b).Diagnostics);
    }

    [Theory]
    [InlineData(ConformanceProfile.None)]
    [InlineData(ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1)]
    [Spec("IMG-001/R4")]
    public void IgnoredProfile_IsAWarningOncePerImage(ConformanceProfile profile)
    {
        var image = TestImages.Png(TestPng.Encode(1, 1, TestPng.Gray, 8, static (_, _) => [1], iccProfile: TestIcc.Rgb));
        var document = Document(image);
        Draw(document, image);

        var result = ConformanceRenderer.Render(document, profile);

        Assert.NotNull(result.Pdf);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-IMG-002", DiagnosticSeverity.Warning), (diagnostic.Code, diagnostic.Severity));
        Assert.Equal("/pages/0/content/0", diagnostic.Path);
    }

    private static JpegImage Cmyk(byte[]? iccProfile = null) =>
        TestImages.Jpeg(TestJpeg.Encode(1, 1, 4, static (_, _) => [0, 0, 0, 0], iccProfile: iccProfile));

    private static DocumentBuilder Document(RasterImage image)
    {
        var document = new DocumentBuilder { Title = "Images", Language = "en" };
        document.AddPage(100, 100);
        Draw(document, image);
        return document;
    }

    private static void Draw(DocumentBuilder document, RasterImage image)
    {
        var page = document.Pages[0];
        page.BeginElement(document.Structure.Add(StructureRole.Figure, "A square"));
        page.DrawImage(image, 10, 10, 50, 50);
        page.End();
    }
}
