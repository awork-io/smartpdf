using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using SmartPdf.Tests.Imaging;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class LayoutConformanceTests
{
    private const string Intro = "Das Geschäftsjahr verlief ruhig — Umsatz, Kosten und Ergebnis lagen im Plan. ";
    private const string Detail = "Jede Region hat ihre Ziele erreicht, und die Zahlen sind geprüft. ";

    private static readonly RenderOptions Options = new() { DefaultFont = TestFonts.NotoSans };

    [ValidatorFact("verapdf")]
    [Spec("LAY-001/R5")]
    public void StyledReport_PassesBothProfilesAndQpdf()
    {
        var pdf = Render(Report());

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("pdftotext")]
    [Spec("LAY-001/R5")]
    public void StyledReport_RoundTripsItsTextExactly()
    {
        var result = SmartPdfRenderer.Render(Report(), Options);
        var pages = PdfToText(Revision(result));

        Assert.Equal(result.Layout.Pages.Count, pages.Length);
        for (var i = 0; i < pages.Length; i++)
        {
            var laidOut = result.Layout.Pages[i].Boxes.Where(static b => b.Text is not null).SelectMany(static b => b.Text!.Split('\n'));
            Assert.Equal(laidOut, Lines(pages[i]));
            Assert.Equal("Jahresbericht 2026 · vertraulich", Lines(pages[i])[0]);
            Assert.Equal($"Seite {i + 1} von {pages.Length}", Lines(pages[i])[^1]);
        }

        // Every word of the source, in reading order, without the repeated header and footer.
        var body = string.Join(' ', pages.SelectMany(static page => Lines(page)[1..^1]));
        Assert.Equal(Words(BodyText()), Words(body));
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-001/R6")]
    public void CSharpAndJson_GiveTheSameBytesThatRenderCleanly()
    {
        var document = Report();

        var result = SmartPdfRenderer.Render(document, Options);
        var json = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(document), Options);

        Assert.True(result.Pdf.Span.SequenceEqual(json.Pdf.Span));
        PdfValidators.WithFile(Revision(result), path =>
        {
            var directory = Directory.CreateTempSubdirectory("smartpdf-layout-");
            try
            {
                var (exitCode, output, error) = ValidatorToolchain.Run(
                    PdfValidators.Tool("mutool"), "draw", "-q", "-N", "-r", "72", "-o", Path.Combine(directory.FullName, "page%d.png"), path);

                Assert.True(exitCode == 0 && error.Length == 0, output + error);
                Assert.Equal(result.Layout.Pages.Count, directory.GetFiles("*.png").Length);
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        });
    }

    private static CosRevision Render(Core.Model.PdfDocument document) => Revision(SmartPdfRenderer.Render(document, Options));

    // The validator helpers take a revision; only its bytes are used.
    private static CosRevision Revision(RenderResult result)
    {
        Assert.Empty(result.Diagnostics);
        Assert.True(result.Layout.Pages.Count >= 3);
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

    private static string[] Lines(string page) => page.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private static string[] Words(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string Repeat(string sentence, int times) => string.Concat(Enumerable.Repeat(sentence, times)).TrimEnd();

    private static string BodyText() => string.Join(
        ' ',
        "Jahresbericht",
        Repeat(Intro, 12),
        "Kennzahlen Umsatz 1.440.000 € Wachstum von 12 % Kunden 318 Unternehmen",
        "Fett gesetzt und farbig betont.",
        "Regionen",
        Repeat(Detail, 40),
        "Ausblick",
        Repeat(Intro, 25));

    private static Core.Model.PdfDocument Report() => new()
    {
        Title = "Jahresbericht 2026",
        Language = "de-DE",
        Author = "Ada Lovelace",
        Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
        Theme = new Theme
        {
            Text = new TextStyle { FontSize = Length.Pt(11), LineHeight = 1.4 },
            Heading1 = new TextStyle { Color = Color.Rgb(20, 60, 120) },
            Strong = new TextStyle { FontFamily = "mono" },
            Emphasis = new TextStyle { Color = Color.Rgb(170, 40, 40) },
        },
        Resources =
        [
            new("mono", ResourceSource.Inline(TestFonts.Bytes("DejaVuSansMono.ttf"))),
            new("chart", ResourceSource.Inline(TestPng.Encode(120, 60, TestPng.Rgb, 8, static (x, y) => y > 59 - (x / 2) ? [40, 90, 160] : [225, 232, 242]))),
            new("seal", ResourceSource.Inline(TestPng.Encode(16, 16, TestPng.Rgba, 8, static (x, y) => [20, 140, 90, (x + y) * 8]))),
        ],
        Sections =
        [
            new Section
            {
                Header = new Column(
                [
                    new Paragraph("Jahresbericht 2026 · vertraulich") { Style = new TextStyle { FontSize = Length.Pt(8), Align = TextAlign.End } },
                    new Divider(),
                    new Spacer(Length.Pt(12)),
                ]),
                Footer = new Paragraph(["Seite ", new PageNumber(), " von ", new PageCount()])
                {
                    Style = new TextStyle { FontSize = Length.Pt(8), Align = TextAlign.Center },
                },
                Content =
                [
                    new Heading(1, "Jahresbericht"),
                    new Paragraph(Repeat(Intro, 12)) { Style = new TextStyle { Align = TextAlign.Justify } },
                    new Spacer(Length.Pt(10)),
                    new Box(
                    [
                        new Heading(2, "Kennzahlen"),
                        new Row(
                        [
                            new Column([new Paragraph("Umsatz"), new Paragraph("1.440.000 €"), new Paragraph("Wachstum von 12 %")]),
                            new Column([new Paragraph("Kunden"), new Paragraph("318 Unternehmen")]),
                            new Image("chart") { Alt = "Umsatz je Quartal, steigend", Width = Length.Pt(120) },
                        ]) { Gap = Length.Pt(12) },
                        new Divider { Color = Color.Rgb(20, 60, 120) },
                        new Paragraph([new Strong("Fett gesetzt"), " und ", new Emphasis("farbig betont"), "."]),
                    ])
                    {
                        KeepTogether = true,
                        Style = new BoxStyle
                        {
                            Background = Color.Rgb(240, 244, 250),
                            Border = new Border { Width = Length.Pt(1), Color = Color.Rgb(120, 150, 200) },
                            CornerRadius = Length.Pt(8),
                            Padding = Edges.All(Length.Pt(12)),
                        },
                    },
                    new Spacer(Length.Pt(10)),
                    new Image("seal") { Alt = AltText.Decorative, Width = Length.Pt(24) },
                    new Heading(2, "Regionen"),
                    new Box([new Paragraph(Repeat(Detail, 40))])
                    {
                        Style = new BoxStyle
                        {
                            Background = Color.Rgba(255, 196, 0, 40),
                            Padding = Edges.All(Length.Pt(10)),
                            Border = new Border { Width = Length.Pt(2), Color = Color.Rgba(200, 140, 0, 160) },
                        },
                    },
                    new Heading(2, "Ausblick") { BreakBefore = true },
                    new Paragraph(Repeat(Intro, 25)),
                ],
            },
        ],
    };
}
