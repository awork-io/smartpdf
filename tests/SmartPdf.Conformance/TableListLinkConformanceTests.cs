using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using SmartPdf.Tests.Showcase;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class TableListLinkConformanceTests
{
    private static readonly RenderOptions Options = new() { DefaultFont = TestFonts.NotoSans };

    [ValidatorFact("verapdf")]
    [Spec("LAY-002/R1")]
    public void Tables_PassVeraPdf() => AssertConforms(Document(
        new Heading(1, "Tables"),
        new Table(
        [
            new TableRow(["", new TableCell("2026") { ColSpan = 2 }]),
            new TableRow(["Region", "H1", "H2"]),
            new TableRow([new TableCell("North") { RowSpan = 2 }, "1", "2"]),
            new TableRow(["3", "4"]),
            new TableRow(["Short"]),
            .. Enumerable.Range(1, 60).Select(static i => new TableRow([$"Row {i}", $"{i}", $"{i * 2}"])),
        ])
        {
            HeaderRows = 2,
            HeaderColumns = 1,
            Style = new TableStyle
            {
                HeaderBackground = Color.Rgb(230, 237, 247),
                AlternateRowBackground = Color.Rgb(245, 248, 252),
                Border = new Border { Width = Length.Pt(1) },
                RowBorder = new Border { Width = Length.Pt(0.5) },
                ColumnBorder = new Border { Width = Length.Pt(0.5) },
            },
        },
        new Table([new TableRow(["no header", "rows"])])));

    [ValidatorFact("verapdf")]
    [Spec("LAY-002/R2")]
    public void Lists_PassVeraPdf() => AssertConforms(Document(
        new Heading(1, "Lists"),
        new List(["first", "second"]) { Ordered = true },
        new List([new ListItem([new Paragraph("outer"), new List(["inner"])])]),
        new List([.. Enumerable.Range(1, 60).Select(static i => new ListItem($"item {i}"))]),
        new Table([new TableRow([new TableCell([new List(["in a cell"])])])])));

    [ValidatorFact("verapdf")]
    [Spec("LAY-002/R3")]
    public void Links_PassBothProfilesAndQpdf()
    {
        var link = new Link("a link that is long enough to wrap onto a second line, with plenty of words in it, and more")
        {
            Uri = "https://example.com/path?query=1",
        };

        var table = new Table(
        [
            new TableRow([new TableCell([new Paragraph([new Link("header link") { Uri = "https://example.com" }])])]),
            .. Enumerable.Range(1, 60).Select(static i => new TableRow([$"{i}"])),
        ])
        {
            HeaderRows = 1,
        };
        var content = new Section
        {
            Header = new Paragraph([new Link("site") { Uri = "https://example.com" }]),
            Content =
            [
                new Heading(1, [new Link([new Strong("Linked heading")]) { Uri = "https://example.com" }]),
                new Paragraph([link, " ", new Link("mail") { Uri = "mailto:a@example.com", Alt = "Write to us" }]),
                table,
            ],
        };

        AssertConforms(Document() with { Sections = [content] });
    }

    [ValidatorFact("verapdf")]
    [Spec("LAY-002/R4")]
    public void Outlines_PassBothProfilesAndQpdf() => AssertConforms(Document(
        new Heading(1, "Über uns"),
        new Heading(2, "Team"),
        new Heading(3, "Büro"),
        new Heading(2, "Zahlen") { BreakBefore = true },
        new Heading(1, "Anhang")));

    [ValidatorFact("verapdf")]
    [Spec("LAY-002/R5")]
    public void Invoice_PassesBothProfilesAndQpdf() => AssertConforms(InvoiceShowcase.Create(), InvoiceShowcase.Options);

    [ValidatorFact("pdftotext")]
    [Spec("LAY-002/R5")]
    public void Invoice_RoundTripsItsTextExactly()
    {
        var result = SmartPdfRenderer.Render(InvoiceShowcase.Create(), InvoiceShowcase.Options);
        var pages = PdfToText(Revision(result));

        Assert.Equal(2, pages.Length);
        for (var i = 0; i < pages.Length; i++)
        {
            var laidOut = result.Layout.Pages[i].Boxes.Where(static b => b.Text is not null).SelectMany(static b => Words(b.Text!));
            Assert.Equal(laidOut, Words(pages[i]));
        }

        Assert.Contains("# Description Qty Unit price Amount", pages[0], StringComparison.Ordinal);
        Assert.Contains("# Description Qty Unit price Amount", pages[1], StringComparison.Ordinal);
        Assert.Contains("billing@nordlicht.example", pages[1], StringComparison.Ordinal);
        Assert.EndsWith("Page 2 of 2\n", pages[1], StringComparison.Ordinal);
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-002/R5")]
    public void Invoice_FromCSharpAndJsonRendersCleanly()
    {
        var result = SmartPdfRenderer.Render(InvoiceShowcase.Create(), InvoiceShowcase.Options);
        var json = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(InvoiceShowcase.Create()), InvoiceShowcase.Options);

        Assert.True(result.Pdf.Span.SequenceEqual(json.Pdf.Span));
        PdfValidators.WithFile(Revision(result), static path =>
        {
            var directory = Directory.CreateTempSubdirectory("smartpdf-invoice-");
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
    }

    private static PdfDocument Document(params BlockNode[] content) => new()
    {
        Title = "Conformance",
        Language = "en",
        Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
        Sections = [new Section { Content = [.. content] }],
    };

    private static void AssertConforms(PdfDocument document, RenderOptions? options = null)
    {
        var revision = Revision(SmartPdfRenderer.Render(document, options ?? Options));

        Assert.Empty(VeraPdf.Failures(revision, "2b"));
        Assert.Empty(VeraPdf.Failures(revision, "ua1"));
        PdfValidators.AssertQpdfClean(revision);
    }

    // The validator helpers take a revision; only its bytes are used.
    private static CosRevision Revision(RenderResult result)
    {
        Assert.Empty(result.Diagnostics);
        return new CosRevision(result.Pdf, 0, 0, [], []);
    }

    private static string[] PdfToText(CosRevision revision)
    {
        string[] pages = [];
        PdfValidators.WithFile(revision, path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", "-raw", path, "-");

            Assert.True(exitCode == 0, error);
            Assert.Empty(error);
            pages = output.Split('\f', StringSplitOptions.RemoveEmptyEntries);
        });

        return pages;
    }

    private static string[] Words(string text) => text.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries);
}
