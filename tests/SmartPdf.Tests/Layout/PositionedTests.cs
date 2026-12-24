using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class PositionedTests
{
    private const string Layer = "/sections/0/foreground";

    private static PdfDocument OnPage(BlockNode layer) =>
        Sections(new Section { Page = Page, Foreground = layer, Content = [Lines("a", 1)] });

    private static (double X, double Y, double Width, double Height) Bounds(RenderResult result, string path)
    {
        var bounds = result.Box(0, path).Bounds;
        return (bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    private static Box Fill() => new([]) { Style = new BoxStyle { Background = Color.Rgb(255, 0, 0) } };

    [Theory]
    [Spec("LAY-004/R2")]
    [InlineData(Anchor.TopLeft, 10, 5)]
    [InlineData(Anchor.TopRight, 250, 5)]
    [InlineData(Anchor.BottomLeft, 10, 175)]
    [InlineData(Anchor.BottomRight, 250, 175)]
    [InlineData(Anchor.Center, 140, 95)]
    public void Anchor_PlacesTheBlockInItsFrame(Anchor anchor, double x, double y)
    {
        var result = Clean(OnPage(new Positioned(Fill())
        {
            Anchor = anchor,
            X = Length.Pt(10),
            Y = Length.Pt(5),
            Width = Length.Pt(40),
            Height = Length.Pt(20),
        }));

        Assert.Equal((x, y, 40, 20), Bounds(result, Layer));
        Assert.Equal((x, y, 40, 20), Bounds(result, Layer + "/child"));
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void WithoutASize_TheBlockIsAsLargeAsItsContent()
    {
        var result = Clean(OnPage(new Positioned(new Paragraph("Hi")) { Anchor = Anchor.TopRight }));

        var (x, y, width, height) = Bounds(result, Layer);
        Assert.InRange(width, 5, 20);
        Assert.Equal((PageWidth, 0, LineHeight), (x + width, y, height));
        Assert.Equal("Hi", result.Box(0, Layer + "/child").Text);
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void ContentWithoutAWidth_TakesTheFrameWidth()
    {
        var result = Clean(OnPage(new Positioned(new Divider()) { Anchor = Anchor.BottomLeft }));

        Assert.Equal((0, PageHeight - 1, PageWidth, 1), Bounds(result, Layer));
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void LongContent_WrapsAtTheFrameWidth()
    {
        var result = Clean(OnPage(new Positioned(new Paragraph(string.Join(' ', Enumerable.Repeat("word", 40))))));

        var (_, _, width, height) = Bounds(result, Layer);
        Assert.True(width <= PageWidth);
        Assert.True(height > LineHeight);
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void PositionedBlocks_AreNotPartOfTheFlow()
    {
        var result = Clean(OnPage(new Column(
        [
            Lines("first", 1),
            new Positioned(Lines("away", 1)) { Anchor = Anchor.Center },
            Lines("second", 1),
            new Row([Lines("left", 1), new Positioned(Lines("out", 1)) { Y = Length.Pt(150) }, Lines("right", 1)]),
        ])
        {
            Gap = Length.Pt(4),
        }));

        Assert.Equal(LineHeight + 4, result.Box(0, Layer + "/children/2").Bounds.Y);
        Assert.Equal(PageWidth / 2, result.Box(0, Layer + "/children/3/children/2").Bounds.X);
        Assert.Equal(150, result.Box(0, Layer + "/children/3/children/1").Bounds.Y);
        Assert.Equal(["first 1", "second 1", "left 1", "right 1", "away 1", "out 1"], result.Text(0)[1..]);
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void NestedPositionedBlock_IsPaintedAfterTheOuterOne()
    {
        var result = Clean(OnPage(new Positioned(new Column([Lines("outer", 1), new Positioned(Lines("inner", 1)) { X = Length.Pt(3) }]))
        {
            Anchor = Anchor.Center,
        }));

        Assert.Equal(["outer 1", "inner 1"], result.Text(0)[1..]);
        Assert.Equal(3, result.Box(0, Layer + "/child/children/1").Bounds.X);
    }

    [Theory]
    [Spec("LAY-004/R2")]
    [InlineData("content")]
    [InlineData("header")]
    public void WithoutAFrame_IsReportedAndPlacedInTheFlow(string where)
    {
        var positioned = new Positioned(Lines("p", 1)) { X = Length.Pt(100) };
        var result = SmartPdfRenderer.Render(
            where == "header"
                ? Sections(new Section { Page = Page, Header = positioned, Content = [Lines("q", 1)] })
                : Doc(positioned, Lines("q", 1)),
            Options);

        var path = where == "header" ? "/sections/0/header" : Body(0);
        Assert.Equal([("SPDF-LAY-009", path)], result.Problems());
        Assert.Equal((Margin, Margin), (result.Box(0, path + "/child").Bounds.X, result.Box(0, path + "/child").Bounds.Y));
        Assert.Equal(Margin + LineHeight, result.Box(0, where == "header" ? Body(0) : Body(1)).Bounds.Y);
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void Rotation_TurnsTheBlockClockwiseAroundItsCentre()
    {
        var result = Clean(OnPage(new Positioned(Fill())
        {
            Anchor = Anchor.Center,
            Width = Length.Pt(100),
            Height = Length.Pt(20),
            Rotation = 90,
        }));

        // The point right of the centre, (200, 100), goes below it, to (150, 50).
        Assert.Contains(
            "q\n0 -1 1 0 50 250 cm\n/Artifact BMC\n1 0 0 rg\n100 90 100 20 re\nf\nEMC\nQ\n",
            LayerStreams.Page(result, 0), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void WithoutRotation_NoMatrixIsWritten()
    {
        var result = Clean(OnPage(new Positioned(Fill()) { Width = Length.Pt(10), Height = Length.Pt(10), Rotation = 360 }));

        Assert.DoesNotContain(" cm\n", LayerStreams.Page(result, 0), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void TurnedLink_IsClickableWhereItIsPainted()
    {
        var link = new Positioned(new Paragraph([new Link(["a long link text"]) { Uri = "https://example.com" }]))
        {
            Anchor = Anchor.Center,
            Rotation = 90,
        };

        var result = Clean(OnPage(link));

        var rect = Regex.Match(Assert.Single(PdfStructure.Annotations(result)), @"/Rect \[([\d.]+) ([\d.]+) ([\d.]+) ([\d.]+)\]")
            .Groups.Values.Skip(1).Select(static g => double.Parse(g.Value, CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(LineHeight, rect[2] - rect[0], 3);
        Assert.Equal(Bounds(result, Layer).Width, rect[3] - rect[1], 1);
        Assert.Equal(PageHeight / 2, (rect[1] + rect[3]) / 2, 1);
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void TurnedFormField_IsReportedAndLeftOut()
    {
        var result = SmartPdfRenderer.Render(
            Doc(new LayerStack(Lines("a", 3))
            {
                Foreground = [new Positioned(new CheckBox("agree") { Label = "Agree" }) { Rotation = 10 }],
            }),
            Options);

        Assert.Equal([("SPDF-LAY-009", Body(0) + "/foreground/0/child")], result.Problems());
        Assert.Empty(PdfStructure.Annotations(result));
    }

    [Theory]
    [Spec("LAY-004/R2")]
    [InlineData("x")]
    [InlineData("y")]
    [InlineData("width")]
    [InlineData("height")]
    [InlineData("rotation")]
    public void UnusableValue_IsReported(string property)
    {
        var positioned = new Positioned(Lines("p", 1));
        positioned = property switch
        {
            "x" => positioned with { X = Length.Pt(double.NaN) },
            "y" => positioned with { Y = Length.Pt(20_000) },
            "width" => positioned with { Width = Length.Pt(-1) },
            "height" => positioned with { Height = Length.Pt(double.PositiveInfinity) },
            _ => positioned with { Rotation = double.NaN },
        };

        var result = SmartPdfRenderer.Render(OnPage(positioned), Options);

        Assert.Contains(("SPDF-LAY-003", $"{Layer}/{property}"), result.Problems());
        Assert.False(result.Pdf.IsEmpty);
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void ContentLargerThanItsBox_IsReported()
    {
        var result = SmartPdfRenderer.Render(OnPage(new Positioned(Lines("p", 3)) { Height = Length.Pt(30) }), Options);

        Assert.Equal([("SPDF-LAY-001", Layer)], result.Problems());
    }

    [Fact]
    [Spec("LAY-004/R2")]
    public void NegativeOffsets_MoveOutOfTheFrame()
    {
        var result = Clean(OnPage(new Positioned(Fill())
        {
            Anchor = Anchor.TopRight,
            X = Length.Pt(-5),
            Y = Length.Pt(-6),
            Width = Length.Pt(10),
            Height = Length.Pt(10),
        }));

        Assert.Equal((PageWidth - 5, -6, 10, 10), Bounds(result, Layer));
    }
}
