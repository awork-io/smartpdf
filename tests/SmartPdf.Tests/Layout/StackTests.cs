using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class StackTests
{
    private static readonly Color Gray = Color.Rgb(240, 240, 240);

    private static Box Card() => new([Lines("card", 2)])
    {
        Style = new BoxStyle { Margin = Edges.All(Length.Pt(10)), Padding = Edges.All(Length.Pt(5)), Background = Gray },
    };

    private static Positioned Badge() => new(new Box([]))
    {
        Anchor = Anchor.TopRight,
        X = Length.Pt(4),
        Y = Length.Pt(4),
        Width = Length.Pt(30),
        Height = Length.Pt(10),
    };

    [Fact]
    [Spec("LAY-004/R3")]
    public void Primary_GivesTheStackItsSizeAndTheLayersItsBounds()
    {
        var result = Clean(
            new LayerStack(Card())
            {
                Background = [new Box([]) { Style = new BoxStyle { Background = Gray } }],
                Foreground = [Badge(), new Positioned(Lines("outside", 4)) { Y = Length.Pt(-20) }],
            },
            Lines("after", 1));

        var bounds = new LayoutRect { X = 30, Y = 30, Width = 240, Height = 50 };
        Assert.Equal(bounds, result.Box(0, Body(0)).Bounds);
        Assert.Equal(bounds, result.Box(0, Body(0) + "/primary").Bounds);
        Assert.Equal(bounds, result.Box(0, Body(0) + "/background/0").Bounds);
        Assert.Equal(new LayoutRect { X = 236, Y = 34, Width = 30, Height = 10 }, result.Box(0, Body(0) + "/foreground/0").Bounds);
        Assert.Equal(90, result.Box(0, Body(1)).Bounds.Y);
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void Layers_ArePaintedAndReadAroundThePrimaryBlock()
    {
        var result = Clean(new LayerStack(Lines("middle", 1))
        {
            Background = [Lines("back", 1)],
            Foreground = [Lines("front", 1), new Positioned(Lines("corner", 1)) { Anchor = Anchor.TopRight }],
        });

        Assert.Equal(["back 1", "middle 1", "front 1", "corner 1"], result.Text(0));
        Assert.Equal("P,P,P,P", PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void LayerThatDoesNotFit_IsReported()
    {
        var result = SmartPdfRenderer.Render(Doc(new LayerStack(Lines("a", 1)) { Background = [Lines("back", 3)] }), Options);

        Assert.Equal([("SPDF-LAY-001", Body(0) + "/background/0")], result.Problems());
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void Stack_IsNotSplitAcrossPages()
    {
        var result = Clean(Lines("a", 6), new LayerStack(Lines("s", 3)));

        Assert.Equal(2, result.Layout.Pages.Count);
        Assert.Equal(Margin, result.Box(1, Body(1)).Bounds.Y);
    }

    [Theory]
    [Spec("LAY-004/R3")]
    [InlineData(false)]
    [InlineData(true)]
    public void StackHigherThanThePage_IsPlacedAndReported(bool inATable)
    {
        var stack = new LayerStack(Lines("s", 9));
        var result = SmartPdfRenderer.Render(
            Doc(inATable ? new Table([new TableRow([new TableCell([stack])])]) : stack, Lines("after", 1)), Options);

        Assert.Contains(result.Diagnostics, static d => d.Code == "SPDF-LAY-001");
        Assert.Equal(2, result.Layout.Pages.Count);
        Assert.Contains("after 1", result.Text(1));
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void IdsInLayers_AreUnique()
    {
        var result = SmartPdfRenderer.Render(
            Doc(new LayerStack(Lines("a", 1) with { Id = "x" }) { Foreground = [new Positioned(Lines("b", 1) with { Id = "x" })] }),
            Options);

        Assert.Equal([("SPDF-LNK-002", Body(0) + "/foreground/0/child/id")], result.Problems());
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void StackWithAHeading_StaysWithTheNextBlock()
    {
        var result = Clean(Lines("a", 6), new LayerStack(new Heading(2, "Title") { Style = new TextStyle { FontSize = Length.Pt(10) } }), Lines("b", 3));

        Assert.Equal(Margin, result.Box(1, Body(1)).Bounds.Y);
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void PageBreakBeforeThePrimaryBlock_MovesTheStack()
    {
        var result = Clean(Lines("a", 1), new LayerStack(Lines("s", 1) with { BreakBefore = true }));

        Assert.Equal(2, result.Layout.Pages.Count);
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void BlockInALayer_CanBeALinkTarget()
    {
        var result = Clean(
            new Paragraph([new Link("go") { TargetId = "seal" }]),
            new LayerStack(Lines("a", 1)) { Foreground = [new Positioned(Lines("seal", 1) with { Id = "seal" }) { X = Length.Pt(50) }] });

        Assert.Contains("/S /GoTo", Assert.Single(PdfStructure.Annotations(result)), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void StackInAPageLayer_IsAFrameOfItsOwn()
    {
        var result = Clean(Sections(new Section
        {
            Page = Page,
            Background = new Positioned(new LayerStack(new Box([]) { Style = new BoxStyle { Height = Length.Pt(40) } }) { Foreground = [Badge()] })
            {
                Anchor = Anchor.Center,
                Width = Length.Pt(100),
            },
            Content = [Lines("a", 1)],
        }));

        var badge = result.Box(0, "/sections/0/background/child/foreground/0").Bounds;
        Assert.Equal((166.0, 84.0), (badge.X, badge.Y));
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void PositionedPrimary_BelongsToTheOuterFrameOrIsReported()
    {
        var positioned = new LayerStack(new Positioned(Lines("p", 1)) { Y = Length.Pt(100) });

        var inLayer = Clean(Sections(new Section { Page = Page, Background = positioned, Content = [Lines("a", 1)] }));
        var inContent = SmartPdfRenderer.Render(Doc(positioned), Options);

        Assert.Equal(100, inLayer.Box(0, "/sections/0/background/primary").Bounds.Y);
        Assert.Equal([("SPDF-LAY-009", Body(0) + "/primary")], inContent.Problems());
    }

    [Fact]
    [Spec("LAY-004/R3")]
    public void StackInAnAutoColumn_IsAsWideAsItsPrimaryBlock()
    {
        var result = Clean(new Table([new TableRow([new TableCell([new LayerStack(new Paragraph("Hi")) { Foreground = [Badge()] }]), new TableCell("rest")])])
        {
            Columns = [TableTrack.Auto, TableTrack.Fr()],
        });

        var stack = result.Layout.Pages[0].Boxes.Single(static b => b.Kind == "stack").Bounds;
        Assert.InRange(stack.Width, 5, 25);
    }
}
