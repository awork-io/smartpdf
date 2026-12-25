using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class TruncationAndClippingConformanceTests
{
    private const double PageSide = 200;
    private const double Margin = 40;
    private const double CardWidth = 120;
    private const double CardHeight = 60;

    private static readonly Color Red = Color.Rgb(220, 38, 38);
    private static readonly Color Blue = Color.Rgb(29, 78, 216);
    private static readonly Color Track = Color.Rgb(199, 210, 254);

    private static readonly RenderOptions Options = new()
    {
        DefaultFont = TestFonts.NotoSans,
        DefaultBoldFont = TestFonts.NotoSans,
    };

    [ValidatorFact("verapdf")]
    [Spec("LAY-005/R1")]
    [Spec("LAY-005/R2")]
    [Spec("LAY-005/R4")]
    public void TruncatedAndClippedContent_PassesPdfA2bAndPdfUA1()
    {
        var revision = Revision(Render(Gantt()));

        Assert.Empty(VeraPdf.Failures(revision, "2b"));
        Assert.Empty(VeraPdf.Failures(revision, "ua1"));
    }

    [ValidatorFact("pdftotext")]
    [Spec("LAY-005/R1")]
    public void TheEllipsis_IsExtractedAsOneCharacter()
    {
        var revision = Revision(Render(Gantt()));

        PdfValidators.WithFile(revision, static path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), path, "-");

            Assert.True(exitCode == 0, error);
            Assert.Contains("\u2026", output, StringComparison.Ordinal);
            Assert.DoesNotContain("...", output, StringComparison.Ordinal);

            // The end of the truncated text is not in the file.
            Assert.DoesNotContain("for sure", output, StringComparison.Ordinal);
        });
    }

    [ValidatorFact("qpdf")]
    [Spec("LAY-005/R4")]
    public void TheGantt_PassesQpdfAndIsTheSameFromJson()
    {
        var document = Gantt();

        var result = Render(document);
        var json = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(document), Options);

        Assert.True(result.Pdf.Span.SequenceEqual(json.Pdf.Span));
        PdfValidators.AssertQpdfClean(Revision(result));
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-005/R4")]
    public void TheGantt_DrawsWithoutWarnings() => MuPdf.Render(Revision(Render(Gantt())));

    [ValidatorFact("mutool")]
    [Spec("LAY-005/R2")]
    public void AChildThatExtendsOutside_PaintsNothingOutsideTheRoundedCorners()
    {
        var clipped = MuPdf.Render(Revision(Render(Overflowing(clip: true))));

        // A pill: the radius is half the height. Pixels that the edge only touches are blended, so leave 1 pt.
        var (inside, outside) = (0, 0);
        foreach (var (x, y, distance) in PixelsFromThePill())
        {
            if (distance > 1)
            {
                Assert.Equal((255, 255, 255), clipped.At(x, y));
                outside++;
            }
            else if (distance < -1)
            {
                AssertColor(Red, clipped.At(x, y));
                inside++;
            }
        }

        Assert.True(inside > 5000 && outside > 30_000, $"{inside} pixels inside, {outside} outside.");

        // The child really covers the corners: without the clip it paints them.
        var unclipped = MuPdf.Render(Revision(Render(Overflowing(clip: false))));
        AssertColor(Red, unclipped.At(Margin + 2.5, PageSide - Margin - 2.5));
    }

    [ValidatorFact("mutool")]
    [Spec("LAY-005/R2")]
    public void TheBorderOfAClippedBox_StaysOnTop()
    {
        var pixels = MuPdf.Render(Revision(Render(Overflowing(clip: true, border: 6))));
        var middle = PageSide - Margin - (CardHeight / 2);

        AssertColor(Blue, pixels.At(Margin + 3, middle));
        AssertColor(Red, pixels.At(Margin + 8, middle));
        AssertColor(Blue, pixels.At(Margin + (CardWidth / 2), PageSide - Margin - 3));
        AssertColor(Color.White, pixels.At(Margin + 2, PageSide - Margin - 2));
    }

    // Every pixel of the page with the distance of its centre from the edge of the pill, negative inside.
    private static IEnumerable<(double X, double Y, double Distance)> PixelsFromThePill()
    {
        const double Radius = CardHeight / 2;
        for (var column = 0; column < PageSide; column++)
        {
            for (var row = 0; row < PageSide; row++)
            {
                // Rows count from the top here, PDF coordinates from the bottom.
                var (x, y) = (column + 0.5, row + 0.5);
                var dx = Math.Max(Math.Max(Margin + Radius - x, x - (Margin + CardWidth - Radius)), 0);
                var dy = Math.Abs(y - (Margin + Radius));
                yield return (x, PageSide - y, Math.Sqrt((dx * dx) + (dy * dy)) - Radius);
            }
        }
    }

    // A card whose child is far larger on every side.
    private static PdfDocument Overflowing(bool clip, double border = 0) => Doc(new Box(
    [
        new LayerStack(new Box([]) { Style = new BoxStyle { Height = Length.Pt(CardHeight - (2 * border)) } })
        {
            Foreground =
            [
                new Positioned(new Box([]) { Style = new BoxStyle { Background = Red } })
                {
                    X = -30, Y = -30, Width = 180, Height = 120,
                },
            ],
        },
    ])
    {
        Style = new BoxStyle
        {
            Width = CardWidth,
            Height = CardHeight,
            CornerRadius = CardHeight / 2,
            Clip = clip,
            Border = border > 0 ? new Border { Width = border, Color = Blue } : null,
        },
    });

    private static PdfDocument Doc(params BlockNode[] content) => new()
    {
        Title = "Clip",
        Language = "en",
        Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
        Theme = new Theme { Text = new TextStyle { FontSize = 9 } },
        Sections =
        [
            new Section
            {
                Page = new PageSetup
                {
                    Size = new PageSize { Width = Length.Pt(PageSide), Height = Length.Pt(PageSide) },
                    Margin = Edges.All(Length.Pt(Margin)),
                },
                Content = [.. content],
            },
        ],
    };

    // The primitives of a Gantt chart: clipped pills with a progress fill, one line labels with links, a link that
    // the clip hides, translucent and turned content.
    private static PdfDocument Gantt()
    {
        BlockNode Pill(double progress) => new Box(
        [
            new Box([]) { Style = new BoxStyle { Width = 120 * progress, Height = 14, Background = Blue } },
        ])
        {
            Style = new BoxStyle { Width = 120, Height = 14, CornerRadius = 7, Clip = true, Background = Track },
        };

        return Doc(
            new LayerStack(Pill(0.6))
            {
                Foreground =
                [
                    new Positioned(new Paragraph([new Link("A task title that is much too long for its pill") { Uri = "https://example.com/task/1" }])
                    {
                        MaxLines = 1,
                        Style = new TextStyle { Color = Color.Parse("#111827CC") },
                    })
                    {
                        X = 4, Y = 0, Width = 112,
                    },
                    new Positioned(Pill(0.3)) { X = 0, Y = 30, Rotation = 10 },
                ],
            },
            new Spacer(40),
            new Box(
            [
                new Paragraph("Two lines of text that wrap in this narrow card and are cut after the second one for sure")
                {
                    MaxLines = 2,
                },
                new Paragraph([new Link("never shown") { Uri = "https://example.com/hidden" }]),
            ])
            {
                Style = new BoxStyle
                {
                    Height = 30,
                    Clip = true,
                    CornerRadius = 6,
                    Padding = Edges.Symmetric(2, 6),
                    Border = new Border { Width = 0.5, Color = Blue },
                },
            });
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

    private static void AssertColor(Color expected, (int Red, int Green, int Blue) actual)
    {
        Assert.InRange(actual.Red, expected.R - 3, expected.R + 3);
        Assert.InRange(actual.Green, expected.G - 3, expected.G + 3);
        Assert.InRange(actual.Blue, expected.B - 3, expected.B + 3);
    }
}
