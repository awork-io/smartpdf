using System.Text.RegularExpressions;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

/// <summary>Vertical alignment, cell borders and rows that are cut. A page has room for 160 pt.</summary>
public sealed class ComplexRowTests
{
    private static readonly Color Grey = Color.Rgb(100, 100, 100);
    private static readonly Color Red = Color.Rgb(200, 0, 0);

    [Fact]
    [Spec("LAY-003/R2")]
    public void VerticalAlign_PlacesTheContentInTheRowHeight()
    {
        var table = new Table(
        [
            new TableRow(
            [
                new TableCell([Lines("tall", 3)]),
                "top",
                new TableCell("middle") { VerticalAlign = VerticalAlign.Middle },
                new TableCell("bottom") { VerticalAlign = VerticalAlign.Bottom },
            ]),
        ]);

        var result = Clean(table);

        Assert.Equal(
            [24, 44, 64],
            Enumerable.Range(1, 3).Select(i => Math.Round(result.Box(0, Cell(0, i) + "/content/0").Bounds.Y, 6)));
        Assert.All(Enumerable.Range(0, 4), i => Assert.Equal(68, result.Box(0, Cell(0, i)).Bounds.Height, 6));
    }

    [Fact]
    [Spec("LAY-003/R2")]
    public void CellBorder_ReplacesTheTableLinesOnItsEdges()
    {
        var table = Grid(new Border { Width = Length.Pt(2), Color = Red });

        var rules = Rules(table);

        // Of the two row lines and the two column lines, those beside the first cell are gone.
        Assert.Equal(2, rules.Count(static r => r.Color == Grey));
        var red = rules.Where(static r => r.Color == Red).Select(static r => r.Bounds).ToArray();
        Assert.Equal(4, red.Length);
        Assert.Equal(2, red.Count(static r => r.Height == 2 && r.Width >= 130));
        Assert.Equal(2, red.Count(static r => r.Width == 2 && r.Height >= RowHeight));
    }

    [Fact]
    [Spec("LAY-003/R2")]
    public void CellBorderOfNoWidth_RemovesTheLinesAroundTheCell()
    {
        var rules = Rules(Grid(new Border { Width = Length.Pt(0) }));

        Assert.Equal(2, rules.Count);
        Assert.All(rules, static r => Assert.Equal(Grey, r.Color));
    }

    [Fact]
    [Spec("LAY-003/R2")]
    public void CellBorder_TakesThePartOfTheOuterBorderItCovers()
    {
        var table = Grid(new Border { Width = Length.Pt(2), Color = Red }) with
        {
            Style = new TableStyle { Border = new Border { Width = Length.Pt(1), Color = Grey } },
        };

        var rules = Rules(table);

        // The top and left sides keep only the half beside the other cell.
        var grey = rules.Where(static r => r.Color == Grey).Select(static r => r.Bounds).ToArray();
        Assert.Equal(4, grey.Length);
        Assert.Contains(grey, static r => r.Y == 20 && r.X == 150 && r.Width == 130);
        Assert.Contains(grey, static r => r.X == 20 && r.Y == 20 + RowHeight && r.Height == RowHeight);
    }

    [Fact]
    [Spec("LAY-003/R2")]
    public void RowTallerThanAPage_ContinuesWithoutLosingContent()
    {
        var table = new Table([new TableRow([new TableCell([Lines("tall", 20)]), "side"])]);

        var result = Clean(table);

        Assert.Equal(3, result.Layout.Pages.Count);
        Assert.Equal(
            Enumerable.Range(1, 20).Select(static i => $"tall {i}"),
            Enumerable.Range(0, 3).SelectMany(page => result.Text(page)).Where(static t => t.StartsWith("tall", StringComparison.Ordinal)));
        Assert.Equal(["side"], result.Text(0).Where(static t => t == "side"));
        Assert.DoesNotContain("side", result.Text(1));
        Assert.All(result.Layout.Pages, static p => Assert.All(p.Boxes, static b =>
        {
            Assert.False(b.Overflow);
            Assert.True(b.Bounds.Y + b.Bounds.Height <= PageHeight - Margin + 0.001, b.NodePath);
        }));

        // Every part keeps both cells.
        Assert.All(Enumerable.Range(0, 3), page => Assert.Equal(130, result.Box(page, Cell(0, 1)).Bounds.Width, 6));
        Assert.Equal("Table(TBody(TR(TD(P),TD(P))))", PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-003/R2")]
    public void CutRow_RepeatsHeaderAndFooterOnEveryPage()
    {
        var table = new Table([new TableRow(["Head"]), new TableRow([new TableCell([Lines("tall", 12)])]), new TableRow(["Foot"])])
        {
            HeaderRows = 1,
            FooterRows = 1,
            RepeatFooterRows = true,
        };

        var result = Clean(Lines("Intro", 2), table);

        var pages = result.Layout.Pages.Count;
        Assert.All(Enumerable.Range(1, pages - 1), page =>
        {
            Assert.Equal("Head", result.Text(page)[0]);
            Assert.Equal("Foot", result.Text(page)[^1]);
        });
        Assert.Equal(
            Enumerable.Range(1, 12).Select(static i => $"tall {i}"),
            Enumerable.Range(0, pages).SelectMany(page => result.Text(page)).Where(static t => t.StartsWith("tall", StringComparison.Ordinal)));
    }

    [Fact]
    [Spec("LAY-003/R2")]
    public void RowThatFitsAPage_IsNotCut()
    {
        var table = new Table([new TableRow([new TableCell([Lines("row", 4)])])]);

        var result = Clean(Lines("Intro", 6), table);

        Assert.DoesNotContain("row 1", result.Text(0));
        Assert.Equal(["row 1", "row 2", "row 3", "row 4"], result.Text(1));
    }

    [Fact]
    [Spec("LAY-003/R2")]
    public void HeadingBeforeACutRow_StaysWithIt()
    {
        var table = new Table([new TableRow([new TableCell([Lines("tall", 12)])])]);

        var result = Clean(Lines("Intro", 4), new Heading(1, "Notes"), table);

        Assert.DoesNotContain("Notes", result.Text(0));
        Assert.Equal(["Notes", "tall 1"], result.Text(1)[..2]);
    }

    [Fact]
    [Spec("LAY-003/R2")]
    public void RowSpanTallerThanAPage_IsCutBetweenRows()
    {
        var table = new Table(
        [
            new TableRow([new TableCell("span") { RowSpan = 8 }, "1"]),
            .. Enumerable.Range(2, 7).Select(static i => new TableRow([$"{i}"])),
        ]);

        var result = Clean(table);

        Assert.Equal(["span", "1", "2", "3", "4", "5"], result.Text(0));
        Assert.Equal(["6", "7", "8"], result.Text(1));
        var tree = PdfStructure.Tree(result);
        Assert.StartsWith("Table(TBody(TR(TD{RowSpan 8}(P),TD(P)),", tree, StringComparison.Ordinal);
        Assert.Equal(8, Regex.Count(tree, "TR\\("));
        Assert.Equal(9, Regex.Count(tree, "TD"));
    }

    [Fact]
    [Spec("LAY-003/R2")]
    public void CutRow_SplitsNestedContentInEveryCell()
    {
        var table = new Table(
        [
            new TableRow(
            [
                new TableCell([new List([.. Enumerable.Range(1, 9).Select(static i => new ListItem($"item {i}"))])]),
                new TableCell([Lines("note", 12)]),
            ]),
        ]);

        var result = Clean(table);

        var text = Enumerable.Range(0, result.Layout.Pages.Count).SelectMany(page => result.Text(page)).ToArray();
        Assert.Equal(9, text.Count(static t => t.StartsWith("item", StringComparison.Ordinal)));
        Assert.Equal(12, text.Count(static t => t.StartsWith("note", StringComparison.Ordinal)));
    }

    private const double RowHeight = 28;

    private static string Cell(int row, int cell) => $"{Body(0)}/rows/{row}/cells/{cell}";

    private static Table Grid(Border border) => new(
        [new TableRow([new TableCell("a") { Border = border }, "b"]), new TableRow(["c", "d"])])
    {
        Style = new TableStyle
        {
            RowBorder = new Border { Width = Length.Pt(1), Color = Grey },
            ColumnBorder = new Border { Width = Length.Pt(1), Color = Grey },
        },
    };

    private static IReadOnlyList<RuleLine> Rules(Table table)
    {
        var fragments = Paginator.Layout(Doc(table), Options, new DiagnosticBag());
        return Assert.IsType<BoxFragment>(Assert.Single(fragments.Pages[0].Body)).Rules;
    }
}
