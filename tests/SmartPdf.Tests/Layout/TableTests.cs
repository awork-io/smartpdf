using System.Text.RegularExpressions;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Fonts;
using UglyToad.PdfPig;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class TableTests
{
    // One 20 pt line with 4 pt padding above and below.
    private const double RowHeight = 28;

    [Fact]
    [Spec("LAY-002/R1")]
    public void Columns_AreFixedContentSizedOrShareTheRest()
    {
        var table = new Table([new TableRow(["a", "Content", "c", "d"])])
        {
            Columns = [TableTrack.Pt(50), TableTrack.Auto, TableTrack.Fr(), TableTrack.Fr(2)],
        };

        var result = Clean(table);

        var cells = Enumerable.Range(0, 4).Select(i => result.Box(0, Cell(0, i)).Bounds).ToArray();
        var text = Width("Content") + 12;
        Assert.Equal(50, cells[0].Width, 6);
        Assert.Equal(text, cells[1].Width, 1);
        Assert.Equal((ContentWidth - 50 - cells[1].Width) / 3, cells[2].Width, 6);
        Assert.Equal(cells[2].Width * 2, cells[3].Width, 6);
        Assert.Equal(ContentWidth, cells.Sum(static c => c.Width), 6);
        Assert.Equal(cells[0].X + 50, cells[1].X, 6);
        Assert.All(cells, static c => Assert.Equal(RowHeight, c.Height, 6));
        Assert.Equal(new LayoutRect { X = 20, Y = 20, Width = ContentWidth, Height = RowHeight }, result.Box(0, Body(0)).Bounds);
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void WithoutColumns_TheWidestRowDecidesAndAllShareTheWidth()
    {
        var result = Clean(new Table([new TableRow(["a", "b"]), new TableRow(["c", "d"])]));

        Assert.Equal(ContentWidth / 2, result.Box(0, Cell(0, 0)).Bounds.Width, 6);
        Assert.Equal(20 + RowHeight, result.Box(0, Cell(1, 1)).Bounds.Y, 6);
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void AutoColumns_LeaveRoomForTheLongestWordOfFrColumns()
    {
        var table = new Table([new TableRow([string.Join(' ', Enumerable.Repeat("long text", 10)), "Unbreakable"])])
        {
            Columns = [TableTrack.Auto, TableTrack.Fr()],
        };

        var result = SmartPdfRenderer.Render(Doc(table), Options);

        Assert.Equal([], result.Problems());
        Assert.Equal(Width("Unbreakable") + 12, result.Box(0, Cell(0, 1)).Bounds.Width, 0.05);
        Assert.Equal("Unbreakable", result.Box(0, Cell(0, 1) + "/content/0").Text);
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void TextStyle_ResolvesFromTableHeaderColumnRowAndCell()
    {
        var table = new Table(
        [
            new TableRow(["H1", "H2"]),
            new TableRow(["a", new TableCell("b") { Style = new TextStyle { Align = TextAlign.Center } }])
            {
                Style = new TextStyle { Color = Color.Rgb(1, 2, 3) },
            },
        ])
        {
            HeaderRows = 1,
            Columns = [TableTrack.Fr(), TableTrack.Fr() with { Align = TextAlign.End }],
            Style = new TableStyle
            {
                Text = new TextStyle { FontSize = Length.Pt(8) },
                HeaderText = new TextStyle { FontSize = Length.Pt(9) },
            },
        };

        var result = Clean(table);

        var header = result.Box(0, Cell(0, 1) + "/content/0").Style!;
        var left = result.Box(0, Cell(1, 0) + "/content/0").Style!;
        var right = result.Box(0, Cell(1, 1) + "/content/0").Style!;
        Assert.Equal((Length.Pt(9), TextAlign.End), (header.FontSize, header.Align));
        Assert.Equal((Length.Pt(8), TextAlign.Start, Color.Rgb(1, 2, 3)), (left.FontSize, left.Align, left.Color));
        Assert.Equal(TextAlign.Center, right.Align);
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void AlignedText_EndsAtTheCellPadding()
    {
        var table = new Table([new TableRow(["12,00"])]) { Columns = [TableTrack.Pt(100) with { Align = TextAlign.End }] };

        var result = Clean(table);

        using var pdf = PdfDocument(result);
        Assert.Equal(20 + 100 - 6, pdf.GetPage(1).Letters[^1].EndBaseLine.X, 1);
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void SpanningCells_CoverTheirColumnsAndRows()
    {
        var table = new Table(
        [
            new TableRow([new TableCell("wide") { ColSpan = 2 }, "c"]),
            new TableRow([new TableCell("tall") { RowSpan = 2 }, "b", "c"]),
            new TableRow(["e", "f"]),
        ])
        {
            Columns = [TableTrack.Pt(60), TableTrack.Pt(70), TableTrack.Pt(80)],
        };

        var result = Clean(table);

        Assert.Equal(130, result.Box(0, Cell(0, 0)).Bounds.Width, 6);
        Assert.Equal(20 + 130, result.Box(0, Cell(0, 1)).Bounds.X, 6);
        Assert.Equal(2 * RowHeight, result.Box(0, Cell(1, 0)).Bounds.Height, 6);
        Assert.Equal(20 + 60, result.Box(0, Cell(2, 0)).Bounds.X, 6);
        Assert.Equal(3 * RowHeight, result.Box(0, Body(0)).Bounds.Height, 6);
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void HeaderRows_RepeatOnEveryContinuedPage()
    {
        var result = Clean(Numbered(12));

        Assert.Equal(3, result.Layout.Pages.Count);
        Assert.All(Enumerable.Range(0, 3), page => Assert.Equal("Item", result.Text(page)[0]));
        Assert.Equal(["Item", "Qty", "Row 1", "1", "Row 2", "2", "Row 3", "3", "Row 4", "4"], result.Text(0));
        Assert.Equal(BreakReason.Continued, result.Box(1, Body(0)).BreakReason);
        Assert.All(result.Layout.Pages, static p => Assert.All(p.Boxes, static b => Assert.False(b.Overflow)));
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void Table_IsTaggedWithHeadersScopesAndSpans()
    {
        var table = new Table(
        [
            new TableRow(["", new TableCell("Year") { ColSpan = 2 }]),
            new TableRow([new TableCell("North") { RowSpan = 2 }, "1", "2"]),
            new TableRow(["3", "4"]),
        ])
        {
            HeaderRows = 1,
            HeaderColumns = 1,
        };

        var result = Clean(table);

        Assert.Equal(
            "Table("
            + "THead(TR(TH{Scope Column},TH{Scope Column ColSpan 2}(P))),"
            + "TBody(TR(TH{Scope Row RowSpan 2}(P),TD(P),TD(P)),TR(TD(P),TD(P))))",
            PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void RepeatedHeaderRows_AreArtifactsAndTagsStayOneTable()
    {
        var result = Clean(Numbered(6));

        var tree = PdfStructure.Tree(result);
        Assert.StartsWith("Table(THead(TR(TH{Scope Column}(P),TH{Scope Column}(P))),TBody(", tree, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(tree, "THead"));
        Assert.Single(Regex.Matches(tree, "Table\\("));
        Assert.Equal(6 * 2, Regex.Count(tree, "TD\\(P\\)"));
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void MissingCellsAreAddedAndCellsThatDoNotFitAreReported()
    {
        var table = new Table(
        [
            new TableRow(["a"]),
            new TableRow(["b", "c", "d"]),
            new TableRow([new TableCell("e") { ColSpan = 3 }]),
            new TableRow([new TableCell("f") { RowSpan = 5 }, new TableCell("g") { ColSpan = 0 }]),
        ])
        {
            Columns = [TableTrack.Fr(), TableTrack.Fr()],
        };

        var result = SmartPdfRenderer.Render(Doc(table), Options);

        Assert.Equal(
            [
                ("SPDF-LAY-007", Body(0) + "/rows/1/cells/2"),
                ("SPDF-LAY-007", Body(0) + "/rows/2/cells/0/colSpan"),
                ("SPDF-LAY-007", Body(0) + "/rows/3/cells/0/rowSpan"),
                ("SPDF-LAY-007", Body(0) + "/rows/3/cells/1/colSpan"),
            ],
            result.Problems());
        Assert.Equal(
            "Table(TBody(TR(TD(P),TD),TR(TD(P),TD(P)),TR(TD{ColSpan 2}(P)),TR(TD(P),TD(P))))",
            PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void RowsJoinedByARowSpan_MoveTogether()
    {
        var table = new Table(
        [
            new TableRow(["a", "1"]),
            new TableRow(["b", "2"]),
            new TableRow(["c", "3"]),
            new TableRow(["d", "4"]),
            new TableRow([new TableCell("e") { RowSpan = 2 }, "5"]),
            new TableRow(["6"]),
        ]);

        var result = Clean(table);

        Assert.Equal(["a", "1", "b", "2", "c", "3", "d", "4"], result.Text(0));
        Assert.Equal(["e", "5", "6"], result.Text(1));
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void Table_MovesWithItsHeadingWhenNoRowFits()
    {
        var result = Clean(Lines("Intro", 5), new Heading(1, "Numbers"), Numbered(2));

        Assert.DoesNotContain("Item", result.Text(0));
        Assert.Equal(["Numbers", "Item"], result.Text(1)[..2]);
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void ContentThatCannotBeCutAndIsTallerThanAPage_IsPlacedAndReported()
    {
        var box = new Box([]) { Style = new BoxStyle { Height = Length.Pt(300) } };
        var table = new Table([new TableRow([new TableCell([box])])]);

        var result = SmartPdfRenderer.Render(Doc(table), Options);

        Assert.Contains(("SPDF-LAY-001", Body(0) + "/rows/0/cells/0/content/0"), result.Problems());
        Assert.False(result.Pdf.IsEmpty);
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void Table_PaintsBackgroundsAlternateRowsAndLines()
    {
        var red = Color.Rgb(200, 0, 0);
        var grey = Color.Rgb(230, 230, 230);
        var line = new Border { Width = Length.Pt(1), Color = Color.Rgb(10, 20, 30) };
        var table = new Table(
            [new TableRow(["H"]), new TableRow(["1"]), new TableRow(["2"]), new TableRow(["3"]) { Background = red }])
        {
            HeaderRows = 1,
            Style = new TableStyle { HeaderBackground = red, AlternateRowBackground = grey, Border = line, RowBorder = line },
        };

        var fragments = Paginator.Layout(Doc(table), Options, new DiagnosticBag());

        var box = Assert.IsType<BoxFragment>(Assert.Single(fragments.Pages[0].Body));
        var rows = box.Children.Cast<BoxFragment>().ToArray();
        Assert.Equal([red, null, grey, red], rows.Select(static r => Assert.IsType<BoxFragment>(r.Children[0]).Decoration.Background));
        // Four sides of the outer line and one line below each row but the last.
        Assert.Equal(4 + 3, box.Rules.Count);
        Assert.All(box.Rules, r => Assert.Equal(line.Color, r.Color));
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void Table_PassesPreflight()
    {
        var document = Doc(Numbered(12)) with { Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1] };

        var result = SmartPdfRenderer.Render(document, Options);

        Assert.Empty(result.Diagnostics);
        Assert.False(result.Pdf.IsEmpty);
    }

    [Fact]
    [Spec("LAY-002/R1")]
    public void HugeSpans_AreLimitedToTwoHundredColumns()
    {
        var table = new Table([new TableRow([new TableCell("wide") { ColSpan = int.MaxValue }, "next"]), new TableRow(["a"])]);

        var result = SmartPdfRenderer.Render(Doc(table), Options);

        Assert.Equal(
            [("SPDF-LAY-007", Body(0) + "/rows/0/cells/0/colSpan"), ("SPDF-LAY-007", Body(0) + "/rows/0/cells/1")],
            result.Problems().Where(static p => p.Code == "SPDF-LAY-007"));
        Assert.Equal(200 + 1, result.Layout.Pages.SelectMany(static p => p.Boxes).Count(static b => b.Kind == "tableCell"));
    }

    private static Table Numbered(int rows) => new(
    [
        new TableRow(["Item", "Qty"]),
        .. Enumerable.Range(1, rows).Select(static i => new TableRow([$"Row {i}", $"{i}"])),
    ])
    {
        HeaderRows = 1,
    };

    private static string Cell(int row, int cell) => $"{Body(0)}/rows/{row}/cells/{cell}";

    // At 10 pt, from the advances of the shaped glyphs.
    private static double Width(string text)
    {
        var run = new OpenTypeTextShaper().Shape(text, TestFonts.NotoSans);
        return run.Glyphs.Sum(static g => (long)g.AdvanceX) * 10.0 / TestFonts.NotoSans.UnitsPerEm;
    }

    private static UglyToad.PdfPig.PdfDocument PdfDocument(RenderResult result) => UglyToad.PdfPig.PdfDocument.Open(result.Pdf.ToArray());
}
