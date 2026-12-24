using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class LayersConformanceTests
{
    // A4 in points, and the sizes of the letterhead.
    private static readonly double PageWidth = PageSize.A4.Width.Points;
    private static readonly double PageHeight = PageSize.A4.Height.Points;
    private static readonly double BarWidth = Length.Mm(8).Points;
    private static readonly double FoldMark = Length.Mm(105).Points;

    private const double BadgeWidth = 48;
    private const double BadgeHeight = 18;
    private const double BadgeInset = 8;

    private static readonly Color Bar = Color.Rgb(29, 78, 216);
    private static readonly Color Paid = Color.Rgb(21, 128, 61);
    private static readonly Color CardBackground = Color.Rgb(241, 245, 249);

    private static readonly RenderOptions Options = new()
    {
        DefaultFont = TestFonts.NotoSans,
        DefaultBoldFont = TestFonts.NotoSans,
    };

    [ValidatorFact("verapdf")]
    [Spec("LAY-004/R1")]
    [Spec("LAY-004/R3")]
    [Spec("LAY-004/R4")]
    public void Letterhead_PassesPdfA2bAndPdfUA1()
    {
        var revision = Revision(Render(Letterhead()));

        Assert.Empty(VeraPdf.Failures(revision, "2b"));
        Assert.Empty(VeraPdf.Failures(revision, "ua1"));
    }

    [ValidatorFact("verapdf")]
    [Spec("LAY-004/R2")]
    [Spec("LAY-004/R3")]
    public void TurnedTaggedContentWithALink_PassesPdfA2bAndPdfUA1()
    {
        var stamp = new Paragraph([new Link("Approved") { Uri = "https://example.com/approval" }]);
        var revision = Revision(Render(new PdfDocument
        {
            Title = "Stamp",
            Language = "en",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Sections =
            [
                new Section
                {
                    Content =
                    [
                        new LayerStack(new Paragraph("Purchase order 17"))
                        {
                            Background = [new Box([]) { Style = new BoxStyle { Background = CardBackground } }],
                            Foreground = [new Positioned(stamp) { Anchor = Anchor.TopRight, Rotation = -20 }],
                        },
                    ],
                },
            ],
        }));

        Assert.Empty(VeraPdf.Failures(revision, "2b"));
        Assert.Empty(VeraPdf.Failures(revision, "ua1"));
    }

    [ValidatorFact("qpdf")]
    [Spec("LAY-004/R4")]
    public void Letterhead_PassesQpdfAndIsTheSameFromJson()
    {
        var document = Letterhead();

        var result = Render(document);
        var json = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(document), Options);

        Assert.True(result.Layout.Pages.Count >= 2);
        Assert.True(result.Pdf.Span.SequenceEqual(json.Pdf.Span));
        PdfValidators.AssertQpdfClean(Revision(result));
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-004/R4")]
    public void Letterhead_DrawsWithoutWarnings()
    {
        var result = Render(Letterhead());

        for (var page = 1; page <= result.Layout.Pages.Count; page++)
        {
            MuPdf.Render(Revision(result), page);
        }
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-004/R1")]
    [Spec("LAY-004/R4")]
    public void AccentBarAndFoldMark_AreOnEveryPageUpToTheEdges()
    {
        var result = Render(Letterhead());

        for (var page = 1; page <= result.Layout.Pages.Count; page++)
        {
            var pixels = MuPdf.Render(Revision(result), page);

            // The bar reaches the top, bottom and left edge of the page, and ends at its width. The page is not a whole
            // number of pixels high, so the lowest row is blended; the middle of the page has a hole mark.
            foreach (var y in new[] { 1.5, PageHeight * 0.4, PageHeight - 1.5 })
            {
                AssertColor(Bar, pixels.At(0.5, y));
                AssertColor(Bar, pixels.At(BarWidth - 1.5, y));
                AssertColor(Color.White, pixels.At(BarWidth + 1.5, y));
            }

            // A fold mark, 1 pt high, 105 mm below the top edge and right of the bar.
            var fold = PageHeight - FoldMark - 1;
            Assert.True(pixels.At(BarWidth + 6, fold + 0.5).Red < 128, "The fold mark is painted.");
            AssertColor(Color.White, pixels.At(BarWidth + 6, fold + 4));
        }
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-004/R2")]
    [Spec("LAY-004/R4")]
    public void Watermark_RunsDiagonallyThroughThePageCentre()
    {
        var result = Render(Letterhead());

        var pixels = MuPdf.Render(Revision(result), 1);

        // #DC262640 over white. Nothing else on the page has this colour.
        var ink = new List<(double X, double Y)>();
        for (var x = 0; x < (int)PageWidth; x++)
        {
            for (var y = 0; y < (int)PageHeight; y++)
            {
                var (red, green, blue) = pixels.At(x, y);
                if (red is >= 243 and <= 249 && green is >= 197 and <= 204 && blue is >= 197 and <= 204)
                {
                    ink.Add((x + 0.5, y + 0.5));
                }
            }
        }

        Assert.True(ink.Count > 2000, $"Only {ink.Count} watermark pixels.");
        var (centerX, centerY) = (ink.Average(static p => p.X), ink.Average(static p => p.Y));
        Assert.InRange(centerX, (PageWidth / 2) - 12, (PageWidth / 2) + 12);
        Assert.InRange(centerY, (PageHeight / 2) - 12, (PageHeight / 2) + 12);

        // The direction of the line through the ink: it rises to the right by the 35 degrees of the rotation.
        var xx = ink.Sum(p => (p.X - centerX) * (p.X - centerX));
        var yy = ink.Sum(p => (p.Y - centerY) * (p.Y - centerY));
        var xy = ink.Sum(p => (p.X - centerX) * (p.Y - centerY));
        Assert.InRange(Math.Atan2(2 * xy, xx - yy) / 2 * 180 / Math.PI, 33, 37);
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-004/R2")]
    [Spec("LAY-004/R3")]
    [Spec("LAY-004/R4")]
    public void Badge_SitsInTheTopRightCornerOfTheCard()
    {
        var result = Render(Letterhead());

        var card = Assert.Single(result.Layout.Pages[0].Boxes, static b => b.Kind == "stack").Bounds;
        var pixels = MuPdf.Render(Revision(result), 1);

        var right = card.X + card.Width - BadgeInset;
        var left = right - BadgeWidth;
        var top = PageHeight - card.Y - BadgeInset;
        var bottom = top - BadgeHeight;
        foreach (var (x, y) in new[] { (left + 1.5, top - 1.5), (right - 1.5, top - 1.5), (left + 1.5, bottom + 1.5), (right - 1.5, bottom + 1.5) })
        {
            AssertColor(Paid, pixels.At(x, y));
        }

        foreach (var (x, y) in new[] { (left - 1.5, top - 1.5), (right + 1.5, top - 1.5), (left + 1.5, top + 1.5), (right - 1.5, bottom - 1.5) })
        {
            AssertColor(CardBackground, pixels.At(x, y));
        }
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-004/R2")]
    public void QuarterTurn_SwapsTheSidesAroundTheSameCentre()
    {
        var red = Color.Rgb(255, 0, 0);
        var result = Render(new PdfDocument
        {
            Title = "Turn",
            Language = "en",
            Sections =
            [
                new Section
                {
                    Page = new PageSetup { Size = new PageSize { Width = Length.Pt(200), Height = Length.Pt(200) } },
                    Background = new Positioned(new Box([]) { Style = new BoxStyle { Background = red } })
                    {
                        Anchor = Anchor.Center,
                        Width = Length.Pt(100),
                        Height = Length.Pt(20),
                        Rotation = 90,
                    },
                },
            ],
        });

        var pixels = MuPdf.Render(Revision(result));

        foreach (var (x, y) in new[] { (91.5, 51.5), (108.5, 148.5), (100.0, 100.0) })
        {
            AssertColor(red, pixels.At(x, y));
        }

        foreach (var (x, y) in new[] { (88.5, 100.0), (111.5, 100.0), (100.0, 48.5), (100.0, 151.5), (55.0, 100.0) })
        {
            AssertColor(Color.White, pixels.At(x, y));
        }
    }

    private static void AssertColor(Color expected, (int Red, int Green, int Blue) actual)
    {
        Assert.InRange(actual.Red, expected.R - 2, expected.R + 2);
        Assert.InRange(actual.Green, expected.G - 2, expected.G + 2);
        Assert.InRange(actual.Blue, expected.B - 2, expected.B + 2);
    }

    private static RenderResult Render(PdfDocument document)
    {
        var result = SmartPdfRenderer.Render(document, Options);
        Assert.Empty(result.Diagnostics);
        return result;
    }

    private static CosRevision Revision(RenderResult result)
    {
        Assert.NotNull(result.Revision);
        return result.Revision;
    }

    // A DIN 5008 letter (form B) with an accent bar, fold marks, a watermark and a paid invoice card.
    private static PdfDocument Letterhead() => new()
    {
        Title = "Rechnung 2026-117",
        Language = "de-DE",
        Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
        Sections =
        [
            new Section
            {
                Page = new PageSetup
                {
                    Margin = new Edges { Top = Length.Mm(45), Right = Length.Mm(20), Bottom = Length.Mm(25), Left = Length.Mm(25) },
                },
                Background = new Column(
                [
                    new Positioned(new Box([]) { Style = new BoxStyle { Background = Bar } })
                    {
                        Width = Length.Mm(8),
                        Height = Length.Mm(297),
                    },
                    Mark(Length.Mm(105)),
                    Mark(Length.Mm(148.5)),
                    Mark(Length.Mm(210)),
                    new Positioned(new Paragraph(
                    [
                        "SmartPdf GmbH · Beispielweg 1 · 20095 Hamburg · ",
                        new Link("example.com") { Uri = "https://example.com" },
                    ])
                    { Style = new TextStyle { FontSize = 8 } })
                    {
                        X = Length.Mm(25),
                        Y = Length.Mm(17),
                    },
                ]),
                Foreground = new Positioned(new Paragraph("CONFIDENTIAL")
                {
                    Style = new TextStyle { FontSize = 72, Color = Color.Parse("#DC262640") },
                })
                {
                    Anchor = Anchor.Center,
                    Rotation = -35,
                },
                Footer = new Paragraph(["Seite ", new PageNumber(), " von ", new PageCount()]),
                Content =
                [
                    Card(),
                    new Heading(1, "Rechnung 2026-117"),
                    .. Enumerable.Range(1, 40).Select(static BlockNode (i) =>
                        new Paragraph($"Position {i}: Beratung und Entwicklung laut Angebot vom 1. Dezember 2026.")),
                ],
            },
        ],
    };

    private static Positioned Mark(Length top) => new(new Divider { Color = Color.Black, Thickness = Length.Pt(1) })
    {
        X = Length.Mm(8),
        Y = top,
        Width = Length.Mm(5),
    };

    private static LayerStack Card() => new(new Box(
    [
        new Paragraph("Rechnungsbetrag"),
        new Paragraph("1.487,50 €") { Style = new TextStyle { FontSize = 20 } },
    ])
    {
        Style = new BoxStyle { Padding = Edges.All(Length.Pt(12)), Background = CardBackground },
    })
    {
        Foreground =
        [
            new Positioned(new Box([new Paragraph("PAID") { Style = new TextStyle { Color = Color.White, Align = TextAlign.Center } }])
            {
                Style = new BoxStyle { Background = Paid },
            })
            {
                Anchor = Anchor.TopRight,
                X = Length.Pt(BadgeInset),
                Y = Length.Pt(BadgeInset),
                Width = Length.Pt(BadgeWidth),
                Height = Length.Pt(BadgeHeight),
            },
        ],
    };
}
