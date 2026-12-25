using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>A typeface of one's own, set with <see cref="RenderOptions.WithFonts"/>, here an OpenType CFF font.</summary>
public sealed class BrandFontConformanceTests
{
    [ValidatorFact("verapdf")]
    [Spec("API-003/R4")]
    public void OwnFont_PassesBothProfilesAndQpdf()
    {
        var pdf = Render();

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);

        // Headings, strong and emphasised text and SVG text use it too; the bundled fonts stay out.
        var bytes = CosText.Latin1(pdf.Bytes);
        Assert.Contains("LibertinusSerif", bytes, StringComparison.Ordinal);
        Assert.DoesNotContain("NotoSans", bytes, StringComparison.Ordinal);
    }

    [ValidatorFact("pdftotext")]
    [Spec("API-003/R4")]
    public void OwnFont_TextIsExtracted()
    {
        PdfValidators.WithFile(Render(), static path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), path, "-");

            Assert.True(exitCode == 0, error);
            Assert.Contains("Brand heading", output, StringComparison.Ordinal);
            Assert.Contains("Strong and emphasised", output, StringComparison.Ordinal);
            Assert.Contains("Logo text", output, StringComparison.Ordinal);
        });
    }

    private static CosRevision Render()
    {
        var font = TestFonts.Parse(TestFonts.Bytes("LibertinusSerif-Regular.otf"));
        var logo = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 30"><text y="20" font-weight="bold">Logo text</text></svg>""";
        var document = new PdfDocument
        {
            Title = "Brand",
            Language = "en",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Resources = [new("logo", ResourceSource.Inline(Encoding.UTF8.GetBytes(logo)))],
            Sections =
            [
                new Section
                {
                    Content =
                    [
                        new Heading(1, "Brand heading"),
                        new Paragraph([new Strong("Strong"), " and ", new Emphasis("emphasised")]),
                        new Image("logo") { Alt = "Logo" },
                    ],
                },
            ],
        };

        var result = Pdf.Render(document, new RenderOptions().WithFonts(font));

        Assert.Empty(result.Diagnostics);
        return result.Revision!;
    }
}
