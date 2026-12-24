using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Fonts;
using SmartPdf.Tests.Imaging;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class FragmentAndStyleTests
{
    private static readonly byte[] Picture = TestPng.Encode(80, 40, TestPng.Rgb, 8, static (_, _) => [200, 40, 40]);

    [Fact]
    [Spec("LAY-001/R1")]
    public void Report_ListsNodesWithPathsAndBoundsFromTheTopLeft()
    {
        var result = Clean(new Paragraph("One"), new Box([new Paragraph("Two")]) { Style = new BoxStyle { Padding = Edges.All(Length.Pt(5)) } });

        var page = Assert.Single(result.Layout.Pages);
        Assert.Equal((1, 0, PageWidth, PageHeight), (page.Number, page.SectionIndex, page.Width, page.Height));
        Assert.Equal(new LayoutRect { X = 20, Y = 20, Width = ContentWidth, Height = 20 }, result.Box(0, Body(0)).Bounds);
        Assert.Equal(new LayoutRect { X = 20, Y = 40, Width = ContentWidth, Height = 30 }, result.Box(0, Body(1)).Bounds);
        Assert.Equal(new LayoutRect { X = 25, Y = 45, Width = 250, Height = 20 }, result.Box(0, Body(1) + "/children/0").Bounds);
        Assert.Equal(["paragraph", "box", "paragraph"], page.Boxes.Select(static b => b.Kind));
        Assert.All(page.Boxes, static b => Assert.Equal((BreakReason.None, false), (b.BreakReason, b.Overflow)));
    }

    [Fact]
    [Spec("LAY-001/R1")]
    public void Report_ShowsTextStyleAndFont()
    {
        var box = Clean(new Heading(2, "Title")).Box(0, Body(0));

        Assert.Equal("Title", box.Text);
        Assert.Equal(Length.Pt(18), box.Style!.FontSize);
        Assert.Equal(2, box.Style.LineHeight);
        Assert.Equal(TestFonts.NotoSans.PostScriptName, box.Font!.PostScriptName);
        Assert.Null(box.Font.Family);
    }

    [Fact]
    [Spec("LAY-001/R1")]
    public void Layout_BuildsFragmentsBeforeAnyPdfIsWritten()
    {
        var bag = new DiagnosticBag();

        var fragments = Paginator.Layout(Doc(new Paragraph("One"), new Divider()), Options, bag);

        var page = Assert.Single(fragments.Pages);
        Assert.Collection(
            page.Body,
            static f => Assert.Equal("One", Assert.Single(Assert.IsType<TextFragment>(f).Lines).Text),
            static f => Assert.IsType<DividerFragment>(f));
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void TextProperties_InheritFromThemeNodeStyleAndRun()
    {
        var document = Doc(
            new Paragraph([new TextRun("x") { Style = new TextStyle { Color = Color.Rgb(1, 2, 3) } }]) { Style = new TextStyle { LineHeight = 1.5 } }) with
        {
            Theme = new Theme
            {
                Text = new TextStyle { FontSize = Length.Pt(9) },
                Paragraph = new TextStyle { FontSize = Length.Pt(14) },
            },
        };

        var fragments = Paginator.Layout(document, Options, new DiagnosticBag());

        var text = Assert.IsType<TextFragment>(fragments.Pages[0].Body[0]);
        Assert.Equal((Length.Pt(14), 1.5), (text.Style.FontSize, text.Style.LineHeight));
        var span = Assert.Single(Assert.Single(text.Lines).Spans);
        Assert.Equal((14d, Color.Rgb(1, 2, 3)), (span.FontSize, span.Color));
    }

    [Theory]
    [InlineData(1, 24)]
    [InlineData(2, 18)]
    [InlineData(3, 14)]
    [InlineData(4, 12)]
    [InlineData(5, 11)]
    [InlineData(6, 10)]
    [Spec("LAY-001/R2")]
    public void Headings_HaveBuiltInSizesThatTheThemeOverrides(int level, double size)
    {
        var document = Doc(new Heading(level, "x")) with { Theme = null, Conformance = [] };

        Assert.Equal(Length.Pt(size), SmartPdfRenderer.Render(document, Options).Box(0, Body(0)).Style!.FontSize);

        var themed = document with
        {
            Theme = new Theme { Heading1 = Themed(), Heading2 = Themed(), Heading3 = Themed(), Heading4 = Themed(), Heading5 = Themed(), Heading6 = Themed() },
        };
        Assert.Equal(Length.Pt(7), SmartPdfRenderer.Render(themed, Options).Box(0, Body(0)).Style!.FontSize);

        static TextStyle Themed() => new() { FontSize = Length.Pt(7) };
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [Spec("LAY-001/R2")]
    public void HeadingLevelOutOfRange_IsReportedAndClamped(int level)
    {
        var result = Render(new Heading(level, "x"));

        Assert.Equal([("SPDF-LAY-002", Body(0) + "/level")], result.Problems());
        Assert.False(result.Pdf.IsEmpty);
        Assert.Equal("x", result.Box(0, Body(0)).Text);
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void StrongAndEmphasis_UseTheThemeFontsAndKeepOneParagraph()
    {
        var document = Doc(new Paragraph(["a ", new Strong("b"), " ", new Emphasis("c")])) with
        {
            Theme = new Theme
            {
                Strong = new TextStyle { FontFamily = "mono" },
                Emphasis = new TextStyle { Color = Color.Rgb(9, 9, 9) },
            },
            Resources = [new("mono", ResourceSource.Inline(TestFonts.Bytes("DejaVuSansMono.ttf")))],
        };

        var fragments = Paginator.Layout(document, Options, new DiagnosticBag());

        var line = Assert.Single(Assert.IsType<TextFragment>(fragments.Pages[0].Body[0]).Lines);
        Assert.Equal("a b c", line.Text);
        Assert.Equal(
            ["NotoSans-Regular", "DejaVuSansMono", "NotoSans-Regular", "NotoSans-Regular"],
            line.Spans.Select(static s => s.Run.Font.PostScriptName));
        Assert.Equal(Color.Rgb(9, 9, 9), line.Spans[^1].Color);
    }

    [Theory]
    [InlineData(TextAlign.Start, 0)]
    [InlineData(TextAlign.Center, 0.5)]
    [InlineData(TextAlign.End, 1)]
    [Spec("LAY-001/R2")]
    public void Alignment_PlacesTheLine(TextAlign align, double share)
    {
        var document = Doc(new Paragraph("word") { Style = new TextStyle { Align = align } });

        var span = Assert.IsType<TextFragment>(Paginator.Layout(document, Options, new DiagnosticBag()).Pages[0].Body[0]).Lines[0].Spans[0];

        Assert.Equal(Margin + (share * (ContentWidth - Width(span.Run, 10))), span.X, 6);
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void JustifiedLines_FillTheWidthExceptTheLast()
    {
        var document = Doc(new Paragraph(string.Join(' ', Enumerable.Repeat("justified words", 8))) { Style = new TextStyle { Align = TextAlign.Justify } });

        var lines = Assert.IsType<TextFragment>(Paginator.Layout(document, Options, new DiagnosticBag()).Pages[0].Body[0]).Lines;

        Assert.True(lines.Count > 1);
        foreach (var line in lines.Take(lines.Count - 1))
        {
            var visible = line.Spans.Sum(static s => Width(s.Run, 10)) - Width(Shape(" "), 10);
            Assert.InRange(visible, ContentWidth - 0.2, ContentWidth + 3.5);
        }

        Assert.True(lines[^1].Spans.Sum(static s => Width(s.Run, 10)) < ContentWidth - 1);
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void RowsShareTheWidthAndColumnsStack()
    {
        var result = Clean(
            new Row(
            [
                new Box([]) { Style = new BoxStyle { Width = Length.Pt(50), Height = Length.Pt(10) } },
                new Paragraph("left"),
                new Spacer(Length.Pt(30)),
                new Paragraph("right"),
            ])
            { Gap = Length.Pt(10) },
            new Column([new Paragraph("a"), new Paragraph("b")]) { Gap = Length.Pt(4) });

        Assert.Equal((20, 50), Horizontal(result.Box(0, Body(0) + "/children/0")));
        Assert.Equal((80, 75), Horizontal(result.Box(0, Body(0) + "/children/1")));
        Assert.Equal((165, 30), Horizontal(result.Box(0, Body(0) + "/children/2")));
        Assert.Equal((205, 75), Horizontal(result.Box(0, Body(0) + "/children/3")));
        Assert.Equal(20, result.Box(0, Body(0)).Bounds.Height);
        Assert.Equal(44, result.Box(0, Body(1)).Bounds.Height);
        Assert.Equal(64, result.Box(0, Body(1) + "/children/1").Bounds.Y);
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void BoxProperties_PlaceTheBoxAndDoNotInherit()
    {
        var style = new BoxStyle
        {
            Margin = Edges.All(Length.Pt(3)),
            Padding = Edges.All(Length.Pt(7)),
            Border = new Border { Width = Length.Pt(1) },
            Width = Length.Pt(100),
        };
        var result = Clean(new Box([new Box([new Paragraph("x")])]) { Style = style });

        Assert.Equal(new LayoutRect { X = 23, Y = 23, Width = 100, Height = 36 }, result.Box(0, Body(0)).Bounds);
        Assert.Equal(new LayoutRect { X = 31, Y = 31, Width = 84, Height = 20 }, result.Box(0, Body(0) + "/children/0").Bounds);
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void SpacersAndDividers_TakeTheirSize()
    {
        var result = Clean(new Spacer(Length.Pt(12)), new Divider { Thickness = Length.Pt(3) }, new Divider());

        Assert.Equal(12, result.Box(0, Body(0)).Bounds.Height);
        Assert.Equal((32, 3), (result.Box(0, Body(1)).Bounds.Y, result.Box(0, Body(1)).Bounds.Height));
        Assert.Equal((35, 1), (result.Box(0, Body(2)).Bounds.Y, result.Box(0, Body(2)).Bounds.Height));
    }

    [Theory]
    [InlineData(null, null, 60, 30)]
    [InlineData(100.0, null, 100, 50)]
    [InlineData(null, 20.0, 40, 20)]
    [InlineData(100.0, 20.0, 40, 20)]
    [InlineData(1000.0, null, 260, 130)]
    [Spec("LAY-001/R2")]
    public void Images_KeepTheirAspectRatio(double? width, double? height, double expectedWidth, double expectedHeight)
    {
        var document = Doc(new Image("picture") { Alt = "A red field", Width = Points(width), Height = Points(height) }) with
        {
            Resources = [new("picture", ResourceSource.Inline(Picture))],
        };

        var bounds = Clean(document).Box(0, Body(0)).Bounds;

        Assert.Equal((expectedWidth, expectedHeight), (bounds.Width, bounds.Height));

        static Length? Points(double? value) => value is { } points ? Length.Pt(points) : null;
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void ExternalResources_AreReadThroughTheHostResolverOnly()
    {
        var document = Doc(new Image("picture") { Alt = "A red field" }) with
        {
            Resources = [new("picture", ResourceSource.External("/etc/passwd"))],
        };

        var denied = SmartPdfRenderer.Render(document, Options);
        var allowed = SmartPdfRenderer.Render(document, Options with { ResourceResolver = new Resolver(_ => Picture) });

        Assert.Equal([("SPDF-IMG-003", Body(0) + "/resourceName")], denied.Problems());
        Assert.Empty(allowed.Diagnostics);
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void TextShaper_IsPluggable()
    {
        var shaper = new CountingShaper();

        SmartPdfRenderer.Render(Doc(new Paragraph("x")), Options with { TextShaper = shaper });

        Assert.True(shaper.Calls > 0);
    }

    private static (double X, double Width) Horizontal(LayoutBox box) => (box.Bounds.X, box.Bounds.Width);

    private static GlyphRun Shape(string text) => new BasicTextShaper().Shape(text, TestFonts.NotoSans);

    private static double Width(GlyphRun run, double size) => run.Glyphs.Sum(static g => g.AdvanceX) * size / run.Font.UnitsPerEm;

    private sealed class Resolver(Func<string, ReadOnlyMemory<byte>?> resolve) : IResourceResolver
    {
        public ReadOnlyMemory<byte>? Resolve(string name, ExternalResource resource) => resolve(name);
    }

    private sealed class CountingShaper : ITextShaper
    {
        public int Calls { get; private set; }

        public GlyphRun Shape(string text, SmartPdf.Core.Fonts.TrueTypeFont font, ShapingOptions? options = null)
        {
            Calls++;
            return new BasicTextShaper().Shape(text, font, options);
        }
    }
}
