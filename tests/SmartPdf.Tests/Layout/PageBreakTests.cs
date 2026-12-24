using SmartPdf.Core.Conformance;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class PageBreakTests
{
    [Fact]
    [Spec("LAY-001/R3")]
    public void PageBreak_StartsANewPageAndPaintsNothing()
    {
        var result = Clean(Lines("a", 1), new PageBreak(), Lines("b", 1));

        Assert.Equal(2, result.Layout.Pages.Count);
        Assert.Equal(["a 1"], result.Text(0));
        Assert.Equal(["b 1"], result.Text(1));
        Assert.Equal(BreakReason.BreakBefore, result.Box(1, Body(2)).BreakReason);
        Assert.DoesNotContain(result.Layout.Pages.SelectMany(static p => p.Boxes), static b => b.NodePath == Body(1));
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void PageBreaks_AtTheEdgesOrNextToEachOther_AddNoPages()
    {
        var result = Clean(new PageBreak(), Lines("a", 1), new PageBreak(), new PageBreak(), Lines("b", 1), new PageBreak());

        Assert.Equal(2, result.Layout.Pages.Count);
        Assert.Equal(["a 1"], result.Text(0));
        Assert.Equal(["b 1"], result.Text(1));
        Assert.Single(Clean(new PageBreak()).Layout.Pages);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void PageBreak_AtTheEndOfAColumnOrBox_AppliesToWhatFollows()
    {
        BlockNode[] nested =
        [
            new Column([Lines("a", 1), new PageBreak()]),
            new Box([Lines("a", 1), new PageBreak()]),
            new Column([new Box([Lines("a", 1), new PageBreak()])]),
        ];
        foreach (var block in nested)
        {
            var result = Clean(block, Lines("b", 1));

            Assert.Equal(2, result.Layout.Pages.Count);
            Assert.Equal(["a 1"], result.Text(0));
            Assert.Equal(["b 1"], result.Text(1));
        }
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void PageBreak_InsideOrAtTheStartOfAColumn_Splits()
    {
        var inside = Clean(new Column([Lines("a", 1), new PageBreak(), Lines("b", 1)]));
        var leading = Clean(Lines("a", 1), new Column([new PageBreak(), Lines("b", 1)]));

        foreach (var result in (RenderResult[])[inside, leading])
        {
            Assert.Equal(2, result.Layout.Pages.Count);
            Assert.Equal(["a 1"], result.Text(0));
            Assert.Equal(["b 1"], result.Text(1));
        }
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void PageBreak_AfterAHeading_SeparatesItFromTheContent()
    {
        var heading = new Heading(1, "Title") { Style = new TextStyle { FontSize = Length.Pt(10) } };

        var result = Clean(heading, new PageBreak(), Lines("b", 1));

        Assert.Equal(["Title"], result.Text(0));
        Assert.Equal(["b 1"], result.Text(1));
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void PageBreak_WithNothingToBreak_IsIgnored()
    {
        var row = new Row([Lines("a", 1), new PageBreak(), Lines("b", 1)]) { Gap = Length.Pt(10) };
        var fixedBox = new Box([Lines("c", 1), new PageBreak(), Lines("d", 1)]) { Style = new BoxStyle { Height = Length.Pt(60) } };
        var document = Sections(new Section
        {
            Page = Page,
            Header = new PageBreak(),
            Footer = new PageBreak(),
            Content = [row, fixedBox],
        });

        var result = Clean(document);

        Assert.Single(result.Layout.Pages);
        // The two columns share the width as if the break were not there.
        Assert.Equal((ContentWidth - 10) / 2, result.Box(0, Body(0) + "/children/0").Bounds.Width, 6);
        Assert.Equal((ContentWidth - 10) / 2, result.Box(0, Body(0) + "/children/2").Bounds.Width, 6);
    }

    [Fact]
    [Spec("LAY-001/R3")]
    public void PageBreak_AddsNoTagsOrArtifacts()
    {
        var broken = Sections(new Section { Page = Page, Content = [Lines("a", 1), new PageBreak(), Lines("b", 1)] })
            with
        { Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1] };
        var hinted = broken with
        {
            Sections = [new Section { Page = Page, Content = [Lines("a", 1), Lines("b", 1) with { BreakBefore = true }] }],
        };

        // BreakBefore is the same request without a node, so the files are the same.
        Assert.Equal(Clean(hinted).Pdf.ToArray(), Clean(broken).Pdf.ToArray());
    }
}
