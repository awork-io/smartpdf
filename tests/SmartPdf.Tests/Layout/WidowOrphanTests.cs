using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

/// <summary>A page has room for 8 lines of 20 pt.</summary>
public sealed class WidowOrphanTests
{
    [Fact]
    [Spec("LAY-003/R4")]
    public void OneLineAtTheTopOfAPage_TakesAnotherWithIt()
    {
        var result = Clean(Lines("a", 9));

        Assert.Equal(7, result.Text(0).Length);
        Assert.Equal(["a 8", "a 9"], result.Text(1));
    }

    [Fact]
    [Spec("LAY-003/R4")]
    public void OneLineAtTheBottomOfAPage_MovesWithTheParagraph()
    {
        var result = Clean(Lines("a", 7), Lines("b", 3));

        Assert.Equal(7, result.Text(0).Length);
        Assert.Equal(["b 1", "b 2", "b 3"], result.Text(1));
        Assert.Equal(BreakReason.Overflow, result.Box(1, Body(1)).BreakReason);
    }

    [Fact]
    [Spec("LAY-003/R4")]
    public void ShortParagraph_IsNotCut()
    {
        var result = Clean(Lines("a", 6), Lines("b", 3));

        Assert.Equal(6, result.Text(0).Length);
        Assert.Equal(3, result.Text(1).Length);
    }

    [Fact]
    [Spec("LAY-003/R4")]
    public void WidowsAndOrphans_CanBeRaisedOrTurnedOff()
    {
        var raised = Clean(Lines("a", 3), Lines("b", 8) with { Orphans = 3, Widows = 4 });
        var off = Clean(Lines("a", 7), Lines("b", 2) with { Orphans = 1, Widows = 1 });

        Assert.Equal(3 + 4, raised.Text(0).Length);
        Assert.Equal(4, raised.Text(1).Length);
        Assert.Equal(8, off.Text(0).Length);
        Assert.Equal(["b 2"], off.Text(1));
    }

    [Fact]
    [Spec("LAY-003/R4")]
    public void PageTooSmallForBothRules_GetsTheLinesThatFit()
    {
        var result = Clean(Lines("a", 20) with { Orphans = 10, Widows = 10 });

        Assert.Equal([8, 8, 4], Enumerable.Range(0, 3).Select(i => result.Text(i).Length));
    }

    [Fact]
    [Spec("LAY-003/R4")]
    public void LongParagraph_KeepsBothRulesOnEveryPage()
    {
        var result = Clean(Lines("a", 17));

        Assert.Equal([8, 7, 2], Enumerable.Range(0, 3).Select(i => result.Text(i).Length));
    }

    [Fact]
    [Spec("LAY-003/R4")]
    public void ValuesBelowOne_AreReported()
    {
        var result = SmartPdfRenderer.Render(Doc(new Paragraph("a") { Orphans = 0, Widows = -1 }), Options);

        Assert.Equal([("SPDF-LAY-003", Body(0) + "/orphans"), ("SPDF-LAY-003", Body(0) + "/widows")], result.Problems());
    }
}
