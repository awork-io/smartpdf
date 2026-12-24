using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

// The body of a test page is 160 pt high: eight lines.
public sealed class PaginationTests
{
    [Fact]
    [Spec("LAY-001/R3")]
    public void Blocks_MoveAndParagraphsSplitBetweenLines()
    {
        var result = Clean(Lines("a", 6), Lines("b", 5), Lines("c", 1));

        Assert.Equal(2, result.Layout.Pages.Count);
        Assert.Equal(["a 1", "a 2", "a 3", "a 4", "a 5", "a 6", "b 1", "b 2"], result.Text(0));
        Assert.Equal(["b 3", "b 4", "b 5", "c 1"], result.Text(1));
        Assert.Equal(BreakReason.Continued, result.Box(1, Body(1)).BreakReason);
        Assert.Equal(20, result.Box(1, Body(1)).Bounds.Y);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void WrappedText_ContinuesOnTheNextPage()
    {
        var words = string.Join(' ', Enumerable.Repeat("pagination", 200));

        var result = Clean(new Paragraph(words));

        Assert.True(result.Layout.Pages.Count > 2);
        var painted = Enumerable.Range(0, result.Layout.Pages.Count).SelectMany(result.Text);
        Assert.Equal(words, string.Join(' ', painted));
        Assert.All(result.Layout.Pages, static p => Assert.All(p.Boxes, static b => Assert.True(b.Bounds.Y + b.Bounds.Height <= PageHeight - Margin)));
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void KeepTogether_MovesTheWholeBlock()
    {
        var result = Clean(Lines("a", 6), Lines("b", 5) with { KeepTogether = true });

        Assert.Equal(6, result.Text(0).Length);
        Assert.Equal(BreakReason.KeepTogether, result.Box(1, Body(1)).BreakReason);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void KeepTogether_TallerThanAPage_SplitsAndIsReported()
    {
        var result = Render(Lines("a", 1), Lines("b", 12) with { KeepTogether = true });

        Assert.Equal(("SPDF-LAY-001", Body(1)), Assert.Single(result.Problems()));
        // It moves to a page of its own first and is cut there.
        Assert.Equal(["a 1"], result.Text(0));
        Assert.Equal((8, 4), (result.Text(1).Length, result.Text(2).Length));
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void KeepWithNext_TakesTheBlockAlong()
    {
        var result = Clean(Lines("a", 6), Lines("b", 2) with { KeepWithNext = true }, Lines("c", 3) with { KeepTogether = true });

        Assert.Equal(6, result.Text(0).Length);
        Assert.Equal(["b 1", "b 2", "c 1", "c 2", "c 3"], result.Text(1));
        Assert.Equal(BreakReason.KeepWithNext, result.Box(1, Body(1)).BreakReason);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void Headings_StayWithTheFollowingContent()
    {
        var heading = new Heading(3, "Heading") { Style = new TextStyle { FontSize = Length.Pt(10) } };

        var result = Clean(Lines("a", 7), heading, Lines("b", 2) with { KeepTogether = true });

        Assert.Equal(7, result.Text(0).Length);
        Assert.Equal(["Heading", "b 1", "b 2"], result.Text(1));
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void BreakBefore_StartsANewPageAlsoInsideContainers()
    {
        var result = Clean(Lines("a", 1), new Column([Lines("b", 1), Lines("c", 1) with { BreakBefore = true }]));

        Assert.Equal(["a 1", "b 1"], result.Text(0));
        Assert.Equal(["c 1"], result.Text(1));
        Assert.Equal(BreakReason.BreakBefore, result.Box(1, Body(1) + "/children/1").BreakReason);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void Boxes_SplitAndKeepTheirPadding()
    {
        var style = new BoxStyle { Padding = Edges.All(Length.Pt(10)), Background = Color.Rgb(240, 240, 240) };

        var result = Clean(new Box([Lines("a", 10)]) { Style = style });

        Assert.Equal(7, result.Text(0).Length);
        Assert.Equal(3, result.Text(1).Length);
        Assert.Equal(30, result.Box(1, Body(0) + "/children/0").Bounds.Y);
        Assert.Equal(80, result.Box(1, Body(0)).Bounds.Height);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void Rows_SplitTheirColumns()
    {
        var result = Clean(new Row([Lines("a", 12), Lines("b", 3)]));

        Assert.Equal(11, result.Text(0).Length);
        Assert.Equal(["a 9", "a 10", "a 11", "a 12"], result.Text(1));
        Assert.Equal(20, result.Box(1, Body(0) + "/children/0").Bounds.X);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void Sections_StartANewPage()
    {
        var document = Sections(
            new Section { Page = Page, Content = [Lines("a", 1)] },
            new Section { Page = Page, Content = [Lines("b", 1)] });

        var result = Clean(document);

        Assert.Equal(1, result.Layout.Pages[1].SectionIndex);
        Assert.Equal(BreakReason.Section, result.Box(1, "/sections/1/content/0").BreakReason);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void HeadersAndFooters_RepeatWithPageNumbers()
    {
        var section = new Section
        {
            Page = Page,
            Header = new Paragraph("Report"),
            Footer = new Paragraph(["Page ", new PageNumber(), " of ", new PageCount()]),
            Content = [Lines("a", 14)],
        };

        var result = Clean(Sections(section));

        Assert.Equal(3, result.Layout.Pages.Count);
        Assert.Equal(["Report", "a 1", "a 2", "a 3", "a 4", "a 5", "a 6", "Page 1 of 3"], result.Text(0));
        Assert.Equal("Page 3 of 3", result.Text(2)[^1]);
        Assert.Equal(160, result.Box(2, "/sections/0/footer").Bounds.Y);
        Assert.Equal(40, result.Box(2, Body(0)).Bounds.Y);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void PageFieldsInTheBody_ShowThePageTheyLandOn()
    {
        var result = Clean(Lines("a", 8), new Paragraph(["This is ", new PageNumber(), "/", new PageCount()]));

        Assert.Equal(["This is 2/2"], result.Text(1));
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void ContentThatCannotFit_IsPlacedAndReported()
    {
        var tall = new Box([]) { Style = new BoxStyle { Height = Length.Pt(500) } };

        var result = Render(Lines("a", 1), tall, Lines("b", 1));

        Assert.Equal(("SPDF-LAY-001", Body(1)), Assert.Single(result.Problems()));
        Assert.True(result.Box(1, Body(1)).Overflow);
        Assert.Equal(["b 1"], result.Text(2));
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void HeaderTallerThanThePage_StillEnds()
    {
        var section = new Section { Page = Page, Header = Lines("h", 20), Content = [Lines("a", 3)] };

        var result = SmartPdfRenderer.Render(Sections(section), Options);

        Assert.Equal(3, result.Layout.Pages.Count);
        Assert.Contains(result.Diagnostics, static d => d.Code == "SPDF-LAY-001");
    }
}
