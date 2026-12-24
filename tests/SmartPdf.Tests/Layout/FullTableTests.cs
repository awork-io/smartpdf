using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

/// <summary>Captions, footers, summaries and header associations. A row of one line is 28 pt high.</summary>
public sealed class FullTableTests
{
    private const double RowHeight = 28;

    [Fact]
    [Spec("LAY-003/R1")]
    public void Caption_IsAboveTheFirstPartAndTheFirstChildOfTheTable()
    {
        var result = Clean(Numbered(8) with { Caption = "Prices" });

        var caption = result.Box(0, Body(0) + "/caption");
        Assert.Equal(("caption", "Prices"), (caption.Kind, caption.Text));
        Assert.Equal(20, caption.Bounds.Y, 6);
        Assert.Equal(caption.Bounds.Y + LineHeight, result.Box(0, Cell(0, 0)).Bounds.Y, 6);
        Assert.DoesNotContain("Prices", result.Text(1));
        var tree = PdfStructure.Tree(result);
        Assert.StartsWith("Table(Caption,THead(", tree, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(tree, "Caption"));
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void Caption_MovesWithTheHeaderAndTheFirstRow()
    {
        // 60 pt are left: enough for the header and one row, not for the caption above them.
        var result = Clean(Lines("Intro", 5), Numbered(2) with { Caption = "Prices" });

        Assert.DoesNotContain("Item", result.Text(0));
        Assert.Equal(["Prices", "Item"], result.Text(1)[..2]);
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void Caption_OfANarrowTableIsAsWideAsItsTextNeeds()
    {
        var table = new Table([new TableRow(["a"])]) { Columns = [TableTrack.Auto], Caption = "A caption of several words" };

        var result = Clean(table);

        var caption = result.Box(0, Body(0) + "/caption");
        Assert.Equal("A caption of several words", caption.Text);
        Assert.True(caption.Bounds.Width > result.Box(0, Cell(0, 0)).Bounds.Width);
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void FooterRows_FollowTheBodyAndAreTaggedTFoot()
    {
        var result = Clean(Totals(2, repeat: false));

        Assert.Equal(
            "Table("
            + "THead(TR(TH{Scope Column}(P),TH{Scope Column}(P))),"
            + "TBody(TR(TD(P),TD(P)),TR(TD(P),TD(P))),"
            + "TFoot(TR(TD(P),TD(P))))",
            PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void RepeatedFooter_IsOnEveryPageAndTaggedOnce()
    {
        var result = Clean(Totals(10, repeat: true));

        Assert.True(result.Layout.Pages.Count > 2);
        Assert.All(Enumerable.Range(0, result.Layout.Pages.Count), page =>
        {
            Assert.Equal(["Item", "Qty"], result.Text(page)[..2]);
            Assert.Equal(["Total", "55"], result.Text(page)[^2..]);
        });
        Assert.All(result.Layout.Pages, static p => Assert.All(p.Boxes, static b => Assert.False(b.Overflow)));
        var tree = PdfStructure.Tree(result);
        Assert.Single(Regex.Matches(tree, "TFoot"));
        Assert.EndsWith(",TFoot(TR(TD(P),TD(P))))", tree, StringComparison.Ordinal);
        Assert.Equal((10 + 1) * 2, Regex.Count(tree, "TD\\(P\\)"));
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void FooterWithoutRepeat_IsOnlyAfterTheLastRow()
    {
        var result = Clean(Totals(10, repeat: false));

        Assert.DoesNotContain("Total", result.Text(0));
        Assert.Equal(["Total", "55"], result.Text(result.Layout.Pages.Count - 1)[^2..]);
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void LinksInRepeatedFooters_BelongToTheTaggedCell()
    {
        var table = Totals(8, repeat: true);
        var footer = new TableRow([new TableCell([new Paragraph([new Link("terms") { Uri = "https://example.com" }])]), "x"]);
        table = table with { Rows = [.. table.Rows.Take(table.Rows.Count - 1), footer] };

        var result = Clean(table);

        var pages = result.Layout.Pages.Count;
        Assert.True(pages > 1);
        Assert.Equal(pages, PdfStructure.Annotations(result).Count);
        var tree = PdfStructure.Tree(result);
        Assert.Contains("TFoot(TR(TD(P(Link(", tree, StringComparison.Ordinal);
        Assert.Equal(pages, Regex.Count(tree, "\\*"));
        Assert.Single(Regex.Matches(tree, "Link"));
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void Summary_IsATableAttribute()
    {
        var result = Clean(Numbered(1) with { Summary = "Quantities by item" });

        Assert.StartsWith("Table{Summary (Quantities by item)}(", PdfStructure.Tree(result), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void HeaderIdsAndHeaders_AreWrittenWithAnIdTree()
    {
        var result = Clean(Matrix());

        Assert.Equal(
            "Table("
            + "THead(TR(TH{Scope Column}(P),TH{Scope Column}(P))),"
            + "TBody("
            + "TR(TH{Scope Row ColSpan 2}(P)),"
            + "TR(TH{Scope Row}(P),TD{Headers [(q1) (north) (north-a)]}(P))))",
            PdfStructure.Tree(result));
        var revision = new SmartPdf.Core.Cos.CosRevision(result.Pdf, 0, 0, [], []);
        var pdf = CosText.Latin1(result.Pdf);
        var names = PdfObjects.Dictionary(revision, PdfObjects.Reference(Regex.Match(pdf, @"<< /Type /StructTreeRoot [^\n]*").Value, "IDTree"));
        var entries = Regex.Matches(names, @"\((?<id>[^)]*)\) (?<number>\d+) 0 R");

        // A name tree is sorted by key.
        Assert.Equal(["corner", "north", "north-a", "q1"], entries.Select(static e => e.Groups["id"].Value));
        Assert.All(entries, e =>
        {
            var element = PdfObjects.Dictionary(revision, int.Parse(e.Groups["number"].Value, CultureInfo.InvariantCulture));
            Assert.Contains($"/S /TH ", element, StringComparison.Ordinal);
            Assert.Contains($"/ID ({e.Groups["id"].Value})", element, StringComparison.Ordinal);
        });
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void WithoutHeaderIds_ThereIsNoIdTree() =>
        Assert.DoesNotContain("/IDTree", CosText.Latin1(Clean(Numbered(1)).Pdf), StringComparison.Ordinal);

    [Fact]
    [Spec("LAY-003/R1")]
    public void DuplicateAndUnknownHeaderNames_AreReportedAndLeftOut()
    {
        var table = new Table(
        [
            new TableRow([new TableCell("a") { HeaderId = "x" }, new TableCell("b") { HeaderId = "x" }]),
            new TableRow([new TableCell("c") { Headers = ["x", "missing"] }, "d"]),
        ])
        {
            HeaderRows = 1,
        };

        var result = SmartPdfRenderer.Render(Doc(table), Options);

        Assert.Equal(
            [("SPDF-LAY-008", Cell(0, 1) + "/headerId"), ("SPDF-LAY-008", Cell(1, 0) + "/headers/1")],
            result.Problems());
        Assert.Contains("TD{Headers [(x)]}", PdfStructure.Tree(result), StringComparison.Ordinal);
        Assert.Single(Regex.Matches(CosText.Latin1(result.Pdf), @"/ID \(x\)"));
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void HeaderIdInASecondTable_IsADuplicate()
    {
        var table = new Table([new TableRow([new TableCell("a") { HeaderId = "x" }])]);

        var result = SmartPdfRenderer.Render(Doc(table, table), Options);

        Assert.Equal([("SPDF-LAY-008", Body(1) + "/rows/0/cells/0/headerId")], result.Problems());
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void FooterCountAndSpansThatLeaveTheirSection_AreReported()
    {
        var spanning = new Table([new TableRow([new TableCell("a") { RowSpan = 2 }]), new TableRow(["b"])]) { FooterRows = 1 };
        var tooMany = new Table([new TableRow(["a"])]) { HeaderRows = 1, FooterRows = 1 };

        var result = SmartPdfRenderer.Render(Doc(spanning, tooMany), Options);

        Assert.Equal(
            [("SPDF-LAY-007", Body(0) + "/rows/0/cells/0/rowSpan"), ("SPDF-LAY-007", Body(1) + "/footerRows")],
            result.Problems());
    }

    [Fact]
    [Spec("LAY-003/R1")]
    public void FullTable_PassesPreflight()
    {
        var document = Doc(Totals(10, repeat: true) with { Caption = "Caption", Summary = "Summary" }, Matrix()) with
        {
            Conformance = [ConformanceProfile.PdfA4, ConformanceProfile.PdfUA2],
        };

        var result = SmartPdfRenderer.Render(document, Options);

        Assert.Empty(result.Diagnostics);
        Assert.False(result.Pdf.IsEmpty);
    }

    private static string Cell(int row, int cell) => $"{Body(0)}/rows/{row}/cells/{cell}";

    private static Table Numbered(int rows) => new(
        [new TableRow(["Item", "Qty"]), .. Enumerable.Range(1, rows).Select(static i => new TableRow([$"Row {i}", $"{i}"]))])
    {
        HeaderRows = 1,
    };

    private static Table Totals(int rows, bool repeat) => Numbered(rows) with
    {
        Rows = [.. Numbered(rows).Rows, new TableRow(["Total", $"{rows * (rows + 1) / 2}"])],
        FooterRows = 1,
        RepeatFooterRows = repeat,
    };

    // A header row, a sub-header over all columns and a row header, all named.
    private static Table Matrix() => new(
    [
        new TableRow([new TableCell("Region") { HeaderId = "corner" }, new TableCell("Q1") { HeaderId = "q1" }]),
        new TableRow([new TableCell("North") { ColSpan = 2, HeaderId = "north" }]),
        new TableRow([new TableCell("A") { HeaderId = "north-a" }, new TableCell("12") { Headers = ["q1", "north", "north-a"] }]),
    ])
    {
        HeaderRows = 1,
    };
}
