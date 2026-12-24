using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Tests;
using SmartPdf.Tests.Showcase;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>
/// The executive report showcase against veraPDF, qpdf, pdftotext and MuPDF. It is rendered from the corpus JSON, which
/// the unit tests keep byte-identical with <c>ExecutiveReportShowcase</c>.
/// </summary>
public sealed class ExecutiveReportConformanceTests
{
    [ValidatorFact("verapdf")]
    [Spec("LAY-002/R5")]
    public void Report_PassesPdfA2bPdfUA1AndQpdf()
    {
        var revision = Revision(Render());

        Assert.Empty(VeraPdf.Failures(revision, "2b"));
        Assert.Empty(VeraPdf.Failures(revision, "ua1"));
        PdfValidators.AssertQpdfClean(revision);
    }

    [ValidatorFact("pdftotext")]
    [Spec("LAY-002/R5")]
    public void Report_RoundTripsItsTextExactly()
    {
        var result = Render();

        PdfValidators.WithFile(Revision(result), path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", "-raw", path, "-");

            Assert.True(exitCode == 0, error);
            Assert.Empty(error);
            var pages = output.Split('\f', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(2, pages.Length);
            for (var i = 0; i < pages.Length; i++)
            {
                var laidOut = result.Layout.Pages[i].Boxes.Where(static b => b.Text is not null).SelectMany(static b => Words(b.Text!));
                Assert.Equal(laidOut, Words(pages[i]));
                Assert.Contains("Market ARR (€M) Share Growth NRR Customers", pages[i], StringComparison.Ordinal);
            }

            // Ligatures and letter spacing read back as the typed characters.
            Assert.Contains("QUARTERLY BUSINESS REVIEW", pages[0], StringComparison.Ordinal);
            Assert.Contains("Efficiency improved alongside growth.", pages[0], StringComparison.Ordinal);
            Assert.Contains("Total 48.6 100 % +32 % 118 % 2,261", pages[1], StringComparison.Ordinal);
            Assert.EndsWith("Page 2 of 2\n", pages[1], StringComparison.Ordinal);
        });
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-002/R5")]
    public void Report_DrawsBothPagesWithoutWarnings() => PdfValidators.WithFile(Revision(Render()), static path =>
    {
        var directory = Directory.CreateTempSubdirectory("smartpdf-report-");
        try
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(
                PdfValidators.Tool("mutool"), "draw", "-q", "-N", "-r", "96", "-o", Path.Combine(directory.FullName, "page%d.png"), path);

            Assert.True(exitCode == 0 && error.Length == 0, output + error);
            Assert.Equal(2, directory.GetFiles("*.png").Length);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    });

    private static RenderResult Render()
    {
        var json = File.ReadAllText(Path.Combine(RepositoryLayout.Root, "tests", "corpus", "executive-report.json"));

        // The report uses the same font resource names as the invoice.
        var result = SmartPdfRenderer.RenderJson(json, InvoiceShowcase.Options);
        Assert.Empty(result.Diagnostics);
        return result;
    }

    // The validator helpers take a revision; only its bytes are used.
    private static CosRevision Revision(RenderResult result) => new(result.Pdf, 0, 0, [], []);

    private static string[] Words(string text) => text.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries);
}
