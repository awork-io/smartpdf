using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class ComplexTableConformanceTests
{
    // Any other font shows that italic text takes the italic default font.
    private static readonly RenderOptions Options = new()
    {
        DefaultFont = TestFonts.NotoSans,
        DefaultItalicFont = TestFonts.DejaVuSansMono,
    };

    [ValidatorFact("verapdf")]
    [Spec("LAY-003/R1")]
    public void TableStructure_PassesBothUniversalAccessibilityProfiles()
    {
        AssertConforms(Document([ConformanceProfile.PdfUA1], Matrix(), Totals()), "ua1");
        AssertConforms(Document([ConformanceProfile.PdfUA2], Matrix(), Totals()), "ua2");
    }

    [ValidatorFact("verapdf")]
    [Spec("LAY-003/R3")]
    [Spec("LAY-003/R5")]
    public void ComplexDocument_PassesPdfA2bAndPdfUA1() =>
        AssertConforms(Complex(ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1), "2b", "ua1");

    [ValidatorFact("verapdf")]
    [Spec("LAY-003/R3")]
    [Spec("LAY-003/R5")]
    public void ComplexDocument_PassesPdfA4AndPdfUA2() =>
        AssertConforms(Complex(ConformanceProfile.PdfA4, ConformanceProfile.PdfUA2), "4", "ua2");

    [ValidatorFact("qpdf")]
    [Spec("LAY-003/R3")]
    [Spec("LAY-003/R5")]
    public void ComplexDocument_PassesQpdfAndIsTheSameFromJson()
    {
        foreach (var document in new[]
        {
            Complex(ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1),
            Complex(ConformanceProfile.PdfA4, ConformanceProfile.PdfUA2),
        })
        {
            var result = SmartPdfRenderer.Render(document, Options);
            var json = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(document), Options);

            Assert.True(result.Layout.Pages.Count >= 4);
            Assert.True(result.Pdf.Span.SequenceEqual(json.Pdf.Span));
            PdfValidators.AssertQpdfClean(Revision(result));
        }
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-003/R5")]
    public void ComplexDocument_DrawsWithoutWarnings()
    {
        var result = SmartPdfRenderer.Render(Complex(ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1), Options);

        PdfValidators.WithFile(Revision(result), path =>
        {
            var directory = Directory.CreateTempSubdirectory("smartpdf-complex-");
            try
            {
                var (exitCode, output, error) = ValidatorToolchain.Run(
                    PdfValidators.Tool("mutool"), "draw", "-q", "-N", "-r", "96", "-o", Path.Combine(directory.FullName, "page%d.png"), path);

                Assert.True(exitCode == 0 && error.Length == 0, output + error);
                Assert.Equal(result.Layout.Pages.Count, directory.GetFiles("*.png").Length);
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        });
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-003/R2")]
    public void CutRowsBordersAndAlignment_DrawAsLaidOut()
    {
        var red = Color.Rgb(255, 0, 0);
        var lines = string.Join('\n', Enumerable.Range(1, 40).Select(static i => $"line {i}"));
        var document = new PdfDocument
        {
            Title = "Rows",
            Language = "en",
            Sections =
            [
                new Section
                {
                    Page = new PageSetup
                    {
                        Size = new PageSize { Width = Length.Pt(300), Height = Length.Pt(200) },
                        Margin = Edges.All(Length.Pt(20)),
                    },
                    Content =
                    [
                        new Table(
                        [
                            new TableRow(
                            [
                                new TableCell(lines),
                                new TableCell("low") { VerticalAlign = VerticalAlign.Bottom, Border = new Border { Width = Length.Pt(4), Color = red } },
                            ]),
                        ]),
                    ],
                },
            ],
        };

        var result = SmartPdfRenderer.Render(document, Options);

        var page = MuPdf.Render(Revision(result));
        Assert.Equal((255, 0, 0), page.At(200, 178));
        Assert.Equal((255, 0, 0), page.At(150, 100));
        Assert.Equal((255, 255, 255), page.At(200, 100));
        PdfValidators.WithFile(Revision(result), static path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("mutool"), "draw", "-q", "-N", "-F", "txt", path);

            Assert.True(exitCode == 0 && error.Length == 0, error);
            var drawn = output.Split('\n').Where(static l => l.StartsWith("line ", StringComparison.Ordinal));
            Assert.Equal(Enumerable.Range(1, 40).Select(static i => $"line {i}"), drawn);
        });
    }

    private static void AssertConforms(PdfDocument document, params string[] flavours)
    {
        var revision = Revision(SmartPdfRenderer.Render(document, Options));

        foreach (var flavour in flavours)
        {
            Assert.Empty(VeraPdf.Failures(revision, flavour));
        }

        PdfValidators.AssertQpdfClean(revision);
    }

    // The validator helpers take a revision; only its bytes are used.
    private static CosRevision Revision(RenderResult result)
    {
        Assert.Empty(result.Diagnostics);
        return new CosRevision(result.Pdf, 0, 0, [], []);
    }

    private static PdfDocument Document(ConformanceProfile[] profiles, params BlockNode[] content) => new()
    {
        Title = "Complex tables",
        Language = "en",
        Conformance = [.. profiles],
        Sections = [new Section { Content = [.. content] }],
    };

    private static PdfDocument Complex(params ConformanceProfile[] profiles)
    {
        var underlined = new TextStyle { Underline = true };
        var sentence = string.Join(' ', Enumerable.Repeat("A sentence that wraps over several lines of the page.", 120));
        var tall = string.Join('\n', Enumerable.Range(1, 90).Select(static i => $"Note {i}"));
        var document = Document(
            profiles,
            new Heading(1, "Contents") { Id = "top" },
            new Paragraph(
            [
                new Link("Sales by region") { TargetId = "sales" },
                ", ",
                new Link("totals") { TargetId = "totals" },
                " and the ",
                new Link("appendix") { TargetId = "appendix" },
                ". ",
                new Emphasis(["Emphasized ", new Link("with a link") { TargetId = "top" }]),
            ]),
            new Paragraph(sentence),
            new Heading(2, "Sales by region") { Id = "sales" },
            Matrix(),
            new Heading(2, "Totals"),
            Totals() with { Id = "totals" },
            new Heading(2, "Appendix") { Id = "appendix" },
            new Table(
            [
                new TableRow(["Topic", "Notes"]),
                new TableRow(
                [
                    new TableCell("Split over pages") { VerticalAlign = VerticalAlign.Middle },
                    new TableCell([new Paragraph(tall), new List(["first", "second"])]),
                ]),
                new TableRow(
                [
                    new TableCell("bottom") { VerticalAlign = VerticalAlign.Bottom },
                    new TableCell("three\nlines\nhigh") { Border = new Border { Width = Length.Pt(2), Color = Color.Rgb(200, 0, 0) } },
                ]),
            ])
            {
                HeaderRows = 1,
                Style = new TableStyle
                {
                    Border = new Border { Width = Length.Pt(1) },
                    RowBorder = new Border { Width = Length.Pt(0.5) },
                    ColumnBorder = new Border { Width = Length.Pt(0.5) },
                },
            });
        return document with
        {
            Theme = new Theme { Link = underlined },
            Sections = [document.Sections[0] with { Header = new Paragraph([new Link("Back to contents") { TargetId = "top" }]) }],
        };
    }

    // Two levels of headers, a sub-header inside the body and cells that name their headers.
    private static Table Matrix() => new(
    [
        new TableRow(
        [
            new TableCell("Region") { RowSpan = 2, HeaderId = "region" },
            new TableCell("2026") { ColSpan = 2, HeaderId = "y2026" },
        ]),
        new TableRow([new TableCell("H1") { HeaderId = "h1", Headers = ["y2026"] }, new TableCell("H2") { HeaderId = "h2", Headers = ["y2026"] }]),
        new TableRow([new TableCell("Europe") { ColSpan = 3, HeaderId = "europe" }]),
        new TableRow(
        [
            new TableCell("North") { HeaderId = "north", Headers = ["region", "europe"] },
            new TableCell("1") { Headers = ["europe", "north", "y2026", "h1"] },
            new TableCell("2") { Headers = ["europe", "north", "y2026", "h2"] },
        ]),
    ])
    {
        HeaderRows = 2,
        Caption = "Sales by region and half year",
        Summary = "Two header rows; a sub-header row names the area of the rows below it.",
    };

    // A repeated header and footer over more than one page, with links in both.
    private static Table Totals() => new(
    [
        new TableRow(["Item", "Amount"]),
        .. Enumerable.Range(1, 70).Select(static i => new TableRow([$"Item {i}", $"{i}"])),
        new TableRow(["Total", new TableCell([new Paragraph([new Link("2485") { Uri = "https://example.com/total" }])])]),
    ])
    {
        HeaderRows = 1,
        HeaderColumns = 1,
        FooterRows = 1,
        RepeatFooterRows = true,
        Caption = new Paragraph([new Strong("Items"), " and their amounts"]),
        Summary = "One item per row with its amount.",
    };
}
