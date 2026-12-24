using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;

namespace SmartPdf.Tests.Layout;

public sealed class FormFieldTests
{
    // 10 pt text on 20 pt lines; a field adds 2 pt above and below, and the label sits 2 pt above the field.
    private const double FieldHeight = 24;
    private const double LabelledHeight = LayoutDocuments.LineHeight + 2 + FieldHeight;

    [Fact]
    [Spec("DOC-003/R1")]
    public void Fields_TakeTheLabelAndTheFieldHeight()
    {
        var result = LayoutDocuments.Clean(
            new TextField("a") { Label = "A" },
            new TextField("b"),
            new TextField("c") { Multiline = true },
            new TextField("d") { Height = Length.Pt(30), Width = Length.Pt(100) },
            new Dropdown("e") { Options = ["x"] });

        Assert.Equal(LabelledHeight, result.Box(0, LayoutDocuments.Body(0)).Bounds.Height, 3);
        Assert.Equal("A", result.Box(0, LayoutDocuments.Body(0)).Text);
        Assert.Equal("textField", result.Box(0, LayoutDocuments.Body(0)).Kind);
        Assert.Equal(FieldHeight, result.Box(0, LayoutDocuments.Body(1)).Bounds.Height, 3);
        Assert.Equal(84, result.Box(0, LayoutDocuments.Body(2)).Bounds.Height, 3);

        // 160 pt of page are used up after the multiline field.
        Assert.Equal(30, result.Box(1, LayoutDocuments.Body(3)).Bounds.Height, 3);
        Assert.Equal("dropdown", result.Box(1, LayoutDocuments.Body(4)).Kind);
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void CheckBox_IsAsHighAsItsLabelLine()
    {
        var result = LayoutDocuments.Clean(new CheckBox("a") { Label = "A" }, new CheckBox("b") { Size = Length.Pt(40) });

        Assert.Equal(LayoutDocuments.LineHeight, result.Box(0, LayoutDocuments.Body(0)).Bounds.Height, 3);
        Assert.Equal(40, result.Box(0, LayoutDocuments.Body(1)).Bounds.Height, 3);
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void Row_KeepsTheFieldWidth()
    {
        var result = LayoutDocuments.Clean(new Row([new TextField("a") { Width = Length.Pt(60) }, new Paragraph("rest")]));

        Assert.Equal(60, result.Box(0, LayoutDocuments.Body(0) + "/children/0").Bounds.Width, 3);
        Assert.Equal(LayoutDocuments.ContentWidth - 60, result.Box(0, LayoutDocuments.Body(0) + "/children/1").Bounds.Width, 3);
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void FieldsInTablesAndLists_AreTaggedInPlace()
    {
        var result = LayoutDocuments.Clean(
            new Table([new TableRow([new TableCell([new CheckBox("a") { Label = "A" }]), "x"])]) { Columns = [TableTrack.Auto, TableTrack.Fr(1)] },
            new List([new ListItem([new TextField("b") { Label = "B" }])]));

        Assert.Equal(
            "Table(TBody(TR(TD(P,Form(*)),TD(P)))),L{ListNumbering Unordered}(LI(Lbl,LBody(P,Form(*))))",
            PdfStructure.Tree(result).Replace("ListNumbering /", "ListNumbering ", StringComparison.Ordinal).Replace("ListNumbering Disc", "ListNumbering Unordered", StringComparison.Ordinal));
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void Field_MovesToTheNextPageAsAWhole()
    {
        var result = LayoutDocuments.Clean(
            LayoutDocuments.Lines("a", 7),
            new TextField("a") { Label = "A" });

        Assert.Equal(2, result.Layout.Pages.Count);
        Assert.Equal(LabelledHeight, result.Box(1, LayoutDocuments.Body(1)).Bounds.Height, 3);
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void FieldsInHeadersAndFooters_AreReportedAndLeftOut()
    {
        var document = LayoutDocuments.Sections(new Section
        {
            Page = LayoutDocuments.Page,
            Footer = new TextField("a") { Label = "A" },
            Content = [LayoutDocuments.Lines("a", 12)],
        });

        var result = SmartPdfRenderer.Render(document, LayoutDocuments.Options);

        Assert.Equal([("SPDF-FRM-005", "/sections/0/footer")], result.Problems());
        Assert.Empty(PdfStructure.Annotations(result));
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void ValuesThatDoNotFit_AreReported()
    {
        var result = LayoutDocuments.Render(new TextField("a") { Width = Length.Pt(20), Value = "much too long for this field" });

        Assert.Equal([("SPDF-LAY-001", LayoutDocuments.Body(0))], result.Problems());
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void FieldsWithoutASize_AreReportedAndLeftOut()
    {
        var result = LayoutDocuments.Render(new TextField("a") { Height = Length.Zero });

        Assert.Equal([("SPDF-LAY-003", LayoutDocuments.Body(0))], result.Problems());
        Assert.Empty(PdfStructure.Annotations(result));
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void PagesWithOnlyFields_HaveNoContentStream()
    {
        var result = LayoutDocuments.Clean(new TextField("a"));

        Assert.DoesNotContain("/Contents ", PdfStructure.Pages(result)[0].Body, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void FieldsWithoutAFont_AreReportedAndLeftOut()
    {
        var result = SmartPdfRenderer.Render(LayoutDocuments.Doc(new TextField("a")), new RenderOptions());

        Assert.Equal([("SPDF-FNT-003", LayoutDocuments.Body(0))], result.Problems());
        Assert.Empty(PdfStructure.Annotations(result));
    }
}
