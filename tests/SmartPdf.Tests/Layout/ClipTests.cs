using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed partial class ClipTests
{
    private static readonly Color Blue = Color.Rgb(29, 78, 216);

    [Fact]
    [Spec("LAY-005/R2")]
    public void AClippedBox_ClipsItsChildrenToTheRoundedRectangle()
    {
        var content = Page(Card(clip: true, radius: 10));

        // The page is 200 pt high and the box starts at (20, 20).
        var clip = Assert.Single(ClipPaths(content));
        Assert.StartsWith("30 130 m\n", clip, StringComparison.Ordinal);
        Assert.Equal(4, Regex.Count(clip, " c\n"));
        Assert.True(content.IndexOf("W\nn\n", StringComparison.Ordinal) < content.IndexOf("BDC", StringComparison.Ordinal));
        Assert.Contains("EMC\nQ\n", content, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-005/R2")]
    public void WithoutCornerRadius_TheClipIsARectangle()
    {
        var content = Page(Card(clip: true, radius: 0));

        Assert.Equal("20 130 100 50 re\n", Assert.Single(ClipPaths(content)));
    }

    [Fact]
    [Spec("LAY-005/R2")]
    public void TheClipLiesInsideTheBorder()
    {
        var box = Card(clip: true, radius: 10) with
        {
            Style = new BoxStyle
            {
                Width = 100,
                Height = 50,
                Clip = true,
                CornerRadius = 10,
                Border = new Border { Width = 4, Color = Blue },
            },
        };

        var clip = Assert.Single(ClipPaths(Page(box)));

        // Inset by 4 pt, with a radius of 6 pt.
        Assert.StartsWith("30 134 m\n", clip, StringComparison.Ordinal);
        Assert.Contains("110 134 l\n", clip, StringComparison.Ordinal);
        Assert.Contains("116 140 c\n", clip, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-005/R2")]
    public void TheBoxItself_IsNotClipped()
    {
        var content = Page(Card(clip: true, radius: 10));

        var background = content.IndexOf("f\n", StringComparison.Ordinal);
        Assert.InRange(background, 0, content.IndexOf("W\nn\n", StringComparison.Ordinal));
    }

    [Fact]
    [Spec("LAY-005/R2")]
    public void WithoutClip_NothingIsClipped()
    {
        var content = Page(Card(clip: false, radius: 10));

        Assert.DoesNotContain("W\nn\n", content, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-005/R2")]
    public void NestedClippedBoxesAndTranslucentContent_KeepTheStatesBalanced()
    {
        var inner = new Box([new Paragraph("Deep") { Style = new TextStyle { Color = Color.Parse("#1D4ED880") } }])
        {
            Style = new BoxStyle { Clip = true, CornerRadius = 4, Background = Color.Parse("#1D4ED840") },
        };
        var outer = new Box([inner]) { Style = new BoxStyle { Clip = true, CornerRadius = 8 } };

        var content = Page(outer);

        Assert.Equal(2, ClipPaths(content).Count);
        Assert.Equal(Regex.Count(content, "(?m)^q$"), Regex.Count(content, "(?m)^Q$"));
    }

    [Fact]
    [Spec("LAY-005/R2")]
    public void AClippedBoxThatIsSplit_ClipsEachPart()
    {
        var box = new Box([Lines("L", 12)]) { Style = new BoxStyle { Clip = true } };

        var result = Clean(box);

        Assert.Equal(2, result.Layout.Pages.Count);
        Assert.Single(ClipPaths(LayerStreams.Page(result, 0)));
        Assert.Single(ClipPaths(LayerStreams.Page(result, 1)));
    }

    [Fact]
    [Spec("LAY-005/R2")]
    public void LinksOutsideTheClip_AreNotClickable()
    {
        var box = new Box(
        [
            new Paragraph([new Link("Seen") { Uri = "https://example.com/seen" }]),
            new Paragraph([new Link("Hidden") { Uri = "https://example.com/hidden" }]),
        ])
        {
            // Room for the first line and half of the second.
            Style = new BoxStyle { Height = 30, Clip = true },
        };

        var annotations = PdfStructure.Annotations(Render(box));

        Assert.Equal(2, annotations.Count);
        var seen = Assert.Single(annotations, static a => a.Contains("/seen", StringComparison.Ordinal));
        var half = Assert.Single(annotations, static a => a.Contains("/hidden", StringComparison.Ordinal));
        Assert.Equal((160.0, 180.0), Heights(seen));
        Assert.Equal((150.0, 160.0), Heights(half));
    }

    [Fact]
    [Spec("LAY-005/R2")]
    public void ALinkWithNothingVisible_HasNoAnnotation()
    {
        var box = new Box([Lines("L", 2), new Paragraph([new Link("Hidden") { Uri = "https://example.com/hidden" }])])
        {
            Style = new BoxStyle { Height = 30, Clip = true },
        };

        Assert.Empty(PdfStructure.Annotations(Render(box)));
    }

    [Fact]
    [Spec("LAY-005/R2")]
    public void AClippedBoxInATurnedBlock_IsClippedInItsOwnCoordinates()
    {
        var stack = new LayerStack(new Box([]) { Style = new BoxStyle { Height = 100 } })
        {
            Foreground = [new Positioned(Card(clip: true, radius: 10)) { X = 20, Y = 20, Rotation = 30 }],
        };

        var content = Page(stack);

        Assert.InRange(content.IndexOf(" cm\n", StringComparison.Ordinal), 0, content.IndexOf("W\nn\n", StringComparison.Ordinal));
        Assert.Single(ClipPaths(content));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [Spec("LAY-005/R2")]
    public void ContentThatTheClipCutsOff_IsNotReportedAsOverflow(bool clip, bool overflow)
    {
        var box = new Box([Lines("L", 3)]) { Style = new BoxStyle { Height = 30, Clip = clip } };

        var result = Render(box);

        Assert.Equal(overflow, result.Box(0, Body(0)).Overflow);
        Assert.Equal(overflow, result.Problems().Contains(("SPDF-LAY-001", Body(0))));
    }

    private static Box Card(bool clip, double radius) => new([new Paragraph("Progress")])
    {
        Style = new BoxStyle { Width = 100, Height = 50, Clip = clip, CornerRadius = Length.Pt(radius), Background = Blue },
    };

    private static string Page(BlockNode node) => LayerStreams.Page(Clean(node), 0);

    // The bottom and top of an annotation in PDF coordinates.
    private static (double Bottom, double Top) Heights(string annotation)
    {
        var rect = RectPattern().Match(annotation);
        return (
            double.Parse(rect.Groups[1].Value, CultureInfo.InvariantCulture),
            double.Parse(rect.Groups[2].Value, CultureInfo.InvariantCulture));
    }

    // The path of each clip, from its first operator to the one before W.
    private static List<string> ClipPaths(string content) =>
        [.. ClipPattern().Matches(content).Select(static m => m.Groups["path"].Value)];

    [GeneratedRegex(@"(?m)(?<path>(?:^[0-9. -]+ (?:m|l|c|re)\n|^h\n)+)W\nn\n")]
    private static partial Regex ClipPattern();

    [GeneratedRegex(@"/Rect \[[0-9.]+ ([0-9.]+) [0-9.]+ ([0-9.]+)\]")]
    private static partial Regex RectPattern();
}
