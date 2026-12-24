using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class ListTests
{
    [Fact]
    [Spec("LAY-002/R2")]
    public void Content_HangsAfterTheMarker()
    {
        var long_ = string.Join(' ', Enumerable.Repeat("wrapped words", 12));

        var result = Clean(new List([long_, "short"]));

        var label = Assert.Single(result.Layout.Pages[0].Boxes, b => b.NodePath == Item(0) && b.Kind == "listLabel");
        var body = Assert.Single(result.Layout.Pages[0].Boxes, b => b.NodePath == Item(0) && b.Kind == "listItem");
        var text = result.Box(0, Item(0) + "/content/0");
        Assert.Equal("•", result.Text(0)[0]);
        Assert.Equal(20, label.Bounds.X, 6);
        Assert.Equal(label.Bounds.X + label.Bounds.Width + 6, text.Bounds.X, 6);
        Assert.Equal(ContentWidth, text.Bounds.X - 20 + text.Bounds.Width, 6);
        Assert.Equal(label.Bounds.Y, text.Bounds.Y, 6);
        Assert.Equal(body.Bounds.Height, text.Bounds.Height, 6);
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(result.Pdf.ToArray());
        var starts = pdf.GetPage(1).Letters.Where(static l => l.Value == "w")
            .Select(static l => Math.Round(l.StartBaseLine.X, 2)).Min();
        Assert.Equal(text.Bounds.X, starts, 1);
    }

    [Fact]
    [Spec("LAY-002/R2")]
    public void OrderedList_NumbersFromStartAndAlignsNumbersAtTheirEnd()
    {
        var result = Clean(new List(["a", "b", "c"]) { Ordered = true, Start = 9 });

        Assert.Equal(["9.", "a", "10.", "b", "11.", "c"], result.Text(0));
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(result.Pdf.ToArray());
        var dots = pdf.GetPage(1).Letters.Where(static l => l.Value == ".").Select(static l => Math.Round(l.EndBaseLine.X, 1));
        Assert.Single(dots.Distinct());
    }

    [Fact]
    [Spec("LAY-002/R2")]
    public void NestedLists_AlternateTheirMarkers()
    {
        var result = Clean(new List([new ListItem([new Paragraph("one"), new List([new ListItem([new Paragraph("two"), new List(["three"])])])])]));

        Assert.Equal(["•", "one", "–", "two", "•", "three"], result.Text(0));
    }

    [Fact]
    [Spec("LAY-002/R2")]
    public void Indent_WidensTheMarkerColumn()
    {
        var result = Clean(new List(["a"]) { Indent = Length.Pt(40) });

        Assert.Equal(20 + 40, result.Box(0, Item(0) + "/content/0").Bounds.X, 6);
    }

    [Fact]
    [Spec("LAY-002/R2")]
    public void List_IsTaggedWithLabelsAndBodies()
    {
        var result = Clean(
            new List([new ListItem([new Paragraph("one"), new List(["two"]) { Ordered = true }]), "three"]));

        Assert.Equal(
            "L{ListNumbering Disc}("
            + "LI(Lbl,LBody(P,L{ListNumbering Decimal}(LI(Lbl,LBody(P))))),"
            + "LI(Lbl,LBody(P)))",
            PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-002/R2")]
    public void Items_SplitBetweenLinesAcrossPages()
    {
        var result = Clean(new List([new ListItem([Lines("first", 5)]), new ListItem([Lines("second", 5)])]));

        Assert.Equal(2, result.Layout.Pages.Count);
        Assert.Equal(["•", "first 1", "first 2", "first 3", "first 4", "first 5", "•", "second 1", "second 2", "second 3"], result.Text(0));
        Assert.Equal(["second 4", "second 5"], result.Text(1));
        Assert.Equal("L{ListNumbering Disc}(LI(Lbl,LBody(P)),LI(Lbl,LBody(P)))", PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-002/R2")]
    public void NullItemsAndNegativeStart_AreReported()
    {
        var result = SmartPdfRenderer.Render(Doc(new List([null!, "a"]) { Ordered = true, Start = -1 }), Options);

        Assert.Equal([("SPDF-LAY-006", Item(0)), ("SPDF-LAY-003", Body(0) + "/start")], result.Problems());
        Assert.Equal(["1.", "a"], result.Text(0));
    }

    private static string Item(int index) => $"{Body(0)}/items/{index}";
}
