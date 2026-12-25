using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Fonts;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class MaxLinesTests
{
    private const string Ellipsis = "\u2026";

    [Fact]
    [Spec("LAY-005/R1")]
    public void MoreLinesThanAllowed_AreCutAndTheLastOneEndsWithAnEllipsis()
    {
        var result = Clean(Lines("L", 5) with { MaxLines = 2 });

        var box = result.Box(0, Body(0));
        Assert.Equal("L 1\nL 2" + Ellipsis, box.Text);
        Assert.Equal(2 * LineHeight, box.Bounds.Height);
        Assert.False(box.Overflow);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [Spec("LAY-005/R1")]
    public void TextThatFits_IsNotChanged(int maxLines)
    {
        var limited = Clean(Lines("L", 5) with { MaxLines = maxLines });
        var unlimited = Clean(Lines("L", 5));

        Assert.True(limited.Pdf.Span.SequenceEqual(unlimited.Pdf.Span));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    [InlineData(true, 3)]
    [Spec("LAY-005/R1")]
    public void TheLastLineFitsTheWidth_WithBothShapers(bool openType, int maxLines)
    {
        ITextShaper shaper = openType ? new OpenTypeTextShaper() : new BasicTextShaper();
        var text = string.Join(' ', Enumerable.Repeat("Workflow approval rollout for every department", 20));

        var result = SmartPdfRenderer.Render(
            Doc(new Paragraph(text) { MaxLines = maxLines }), Options with { TextShaper = shaper });

        Assert.Empty(result.Diagnostics);
        var lines = result.Box(0, Body(0)).Text!.Split('\n');
        Assert.Equal(maxLines, lines.Length);
        Assert.EndsWith(Ellipsis, lines[^1], StringComparison.Ordinal);
        Assert.All(lines, line => Assert.True(Width(line, shaper) <= ContentWidth, $"'{line}' is too wide."));
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void OnlyTheLastLineDiffersFromUnlimitedWrapping()
    {
        var text = string.Join(' ', Enumerable.Repeat("Workflow approval rollout for every department", 6));

        var full = Clean(new Paragraph(text)).Box(0, Body(0)).Text!.Split('\n');
        var cut = Clean(new Paragraph(text) { MaxLines = 3 }).Box(0, Body(0)).Text!.Split('\n');

        Assert.Equal(full[..2], cut[..2]);
        Assert.StartsWith(cut[2][..^1], full[2], StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void WhiteSpaceBeforeTheEllipsis_IsRemoved()
    {
        // "ab cd" just fits, "ab cd…" and "ab c…" do not, so "ab " is what is left.
        var result = Narrow(new Paragraph("ab cd ef") { MaxLines = 1 }, Width("ab cd"));

        Assert.Equal("ab" + Ellipsis, result.Box(0, Body(0) + "/children/0").Text);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void AWordWiderThanTheLine_IsCutBetweenLetters()
    {
        var result = Narrow(new Paragraph(new string('m', 80)) { MaxLines = 1 }, 100);

        var text = result.Box(0, Body(0) + "/children/0").Text!;
        Assert.Matches("^m+\u2026$", text);
        Assert.True(Width(text) <= 100);
        Assert.True(Width("m" + text) > 100, "Another letter would have fitted.");
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void CombiningMarks_StayWithTheirLetter()
    {
        for (var width = 30; width <= 60; width++)
        {
            var result = Narrow(new Paragraph(string.Concat(Enumerable.Repeat("q\u0301", 60))) { MaxLines = 1 }, width);

            var text = result.Box(0, Body(0) + "/children/0").Text!;
            Assert.Matches("^(q\u0301)+\u2026$", text);
        }
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void SurrogatePairs_AreNotSplit()
    {
        for (var width = 30; width <= 60; width++)
        {
            var result = Narrow(new Paragraph(string.Concat(Enumerable.Repeat("\U0001D400", 60))) { MaxLines = 1 }, width);

            var text = result.Box(0, Body(0) + "/children/0").Text!;
            Assert.Matches("^(\U0001D400)+\u2026$", text);
        }
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void AHardBreakAfterTheLastLine_GetsAnEllipsis()
    {
        var result = Clean(new Paragraph("short\nmore") { MaxLines = 1 });

        Assert.Equal("short" + Ellipsis, result.Box(0, Body(0)).Text);
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void ABlankLastLine_IsJustTheEllipsis()
    {
        var result = Clean(new Paragraph("first\n\nthird") { MaxLines = 2 });

        Assert.Equal("first\n" + Ellipsis, result.Box(0, Body(0)).Text);
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void TheEllipsisTakesTheStyleAndLinkOfTheLastKeptText()
    {
        var paragraph = new Paragraph(
        [
            new TextRun("Plain "),
            new Link([new Strong("bold linked words that go on and on and on and on and on")]) { Uri = "https://example.com/task" },
            new TextRun(" and a tail that is not kept"),
        ])
        {
            MaxLines = 1,
        };
        var options = Options with { DefaultBoldFont = TestFonts.DejaVuSansMono };

        var result = SmartPdfRenderer.Render(Doc(paragraph), options);

        Assert.Empty(result.Diagnostics);
        var line = Assert.Single(Fragments(Doc(paragraph), options).Lines);
        var last = line.Spans[^1];
        Assert.EndsWith(Ellipsis, last.Run.Text, StringComparison.Ordinal);
        Assert.Same(TestFonts.DejaVuSansMono, last.Run.Font);
        Assert.Equal("https://example.com/task", last.Source.Link!.Uri);
        Assert.Single(PdfStructure.Annotations(result));
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void TextAfterTheCut_IsNeitherPaintedNorLinked()
    {
        var paragraph = new Paragraph(
        [
            new TextRun("A first line that is long enough to fill the whole width of this page, "),
            new Link("a hidden link") { Uri = "https://example.com/hidden" },
        ])
        {
            MaxLines = 1,
        };

        var result = Clean(paragraph);

        Assert.DoesNotContain("hidden", result.Box(0, Body(0)).Text!, StringComparison.Ordinal);
        Assert.Empty(PdfStructure.Annotations(result));
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void AFontWithoutTheEllipsisGlyph_UsesThreeFullStops()
    {
        var synthetic = new SyntheticFont { Cmap = SyntheticFont.CmapTable((3, 1, SyntheticFont.CmapFormat4((0x20, 0x7E, 1)))) };
        for (var i = 0x20; i <= 0x7E; i++)
        {
            synthetic.Glyphs.Add(SyntheticFont.SimpleGlyph(0, 0, 400, 700));
        }

        var options = Options with { DefaultFont = TestFonts.Parse(synthetic.Build()) };

        // Every glyph is 5 pt wide at 10 pt, so 52 of them fit the 260 pt line.
        var result = SmartPdfRenderer.Render(Doc(new Paragraph(new string('a', 120)) { MaxLines = 1 }), options);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new string('a', 49) + "...", result.Box(0, Body(0)).Text);
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void ALineNarrowerThanTheEllipsis_HoldsItAloneAndOverflows()
    {
        var result = Narrow(new Paragraph("Wide words") { MaxLines = 1 }, 2);

        var box = result.Box(0, Body(0) + "/children/0");
        Assert.Equal(Ellipsis, box.Text);
        Assert.True(box.Overflow);
        Assert.Equal([("SPDF-LAY-001", Body(0) + "/children/0")], result.Problems());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [Spec("LAY-005/R1")]
    public void ALimitBelowOne_IsReportedAndIgnored(int maxLines)
    {
        var result = Render(Lines("L", 3) with { MaxLines = maxLines });

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-LAY-011", Body(0) + "/maxLines"), (diagnostic.Code, diagnostic.Path));
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("LAY-005/R1", diagnostic.RequirementId);
        Assert.Equal("L 1\nL 2\nL 3", result.Box(0, Body(0)).Text);
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void ATableCaption_HasALimitToo()
    {
        var table = new Table([new TableRow(["cell"])])
        {
            Columns = [TableTrack.Pt(60)],
            Caption = new Paragraph("first\nsecond") { MaxLines = 1 },
        };

        var result = Clean(table);

        Assert.Equal("first" + Ellipsis, result.Box(0, Body(0) + "/caption").Text);
    }

    [Fact]
    [Spec("LAY-005/R1")]
    public void AnInvalidLimitInACaption_IsReportedOnce()
    {
        var table = new Table([new TableRow(["cell"])]) { Caption = new Paragraph("Caption") { MaxLines = 0 } };

        var result = Render(table);

        Assert.Equal([("SPDF-LAY-011", Body(0) + "/caption/maxLines")], result.Problems());
    }

    private static TextFragment Fragments(PdfDocument document, RenderOptions options)
    {
        var page = Paginator.Layout(document, options, new DiagnosticBag()).Pages[0];
        return Assert.IsType<TextFragment>(Assert.Single(page.Body));
    }

    // A paragraph in a box of a given width.
    private static RenderResult Narrow(Paragraph paragraph, double width) =>
        SmartPdfRenderer.Render(
            Doc(new Box([paragraph]) { Style = new BoxStyle { Width = Length.Pt(width) } }), Options);

    private static double Width(string text, ITextShaper? shaper = null)
    {
        var font = TestFonts.NotoSans;
        var run = (shaper ?? new OpenTypeTextShaper()).Shape(text, font);
        return run.Glyphs.Sum(static g => (long)g.AdvanceX) * 10.0 / font.UnitsPerEm;
    }
}
