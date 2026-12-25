using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Fonts;
using SmartPdf.Svg;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Fonts;
using SmartPdf.Tests.Layout;
using Xunit;
using static SmartPdf.Tests.Svg.SvgSample;

namespace SmartPdf.Tests.Svg;

public sealed partial class SvgTextTests
{
    private static TrueTypeFont Font => DefaultFonts.Regular;

    [Fact]
    [Spec("SVG-001/R9")]
    public void Text_BecomesSpansWithInheritedStyles()
    {
        var text = Text(
            "<g font-size=\"20\" font-weight=\"bold\" fill=\"red\"><text x=\"10\" y=\"30\" text-anchor=\"middle\">A"
            + "<tspan font-weight=\"400\" font-size=\"50%\" dx=\"2\" dy=\"1em\">B</tspan><tspan font-style=\"italic\" fill=\"blue\">C</tspan></text></g>");

        Assert.Equal(["A", "B", "C"], text.Spans.Select(static span => span.Text));
        Assert.Equal((10, 30, 20, true, SvgTextAnchor.Middle), (text.Spans[0].X, text.Spans[0].Y, text.Spans[0].FontSize, text.Spans[0].Bold, text.Spans[0].Anchor));
        Assert.Equal((null, null, 2, 10, 10, false), (text.Spans[1].X, text.Spans[1].Y, text.Spans[1].Dx, text.Spans[1].Dy, text.Spans[1].FontSize, text.Spans[1].Bold));
        Assert.Equal((true, Color.Parse("#0000FF")), (text.Spans[2].Italic, text.Spans[2].Fill!.Color));
        Assert.Equal(Color.Parse("#FF0000"), text.Spans[0].Fill!.Color);
    }

    [Theory]
    [Spec("SVG-001/R9")]
    [InlineData("<text>  Hello\n\t  World  </text>", "Hello World")]
    [InlineData("<text><tspan>Hello</tspan> <tspan>World</tspan></text>", "Hello| |World")]
    [InlineData("<text>\n  <tspan x=\"0\">One</tspan>\n  <tspan x=\"0\">Two</tspan>\n</text>", "One|Two")]
    [InlineData("<text><tspan>A </tspan> B</text>", "A |B")]
    [InlineData("<text xml:space=\"preserve\">  a  b </text>", "  a  b ")]
    [InlineData("<text><![CDATA[<a & b>]]></text>", "<a & b>")]
    [InlineData("<text>a<title>t</title><a><tspan>b</tspan></a></text>", "a|b")]
    [InlineData("<text>a<tspan> </tspan><tspan x=\"5\"><tspan>b</tspan></tspan>c</text>", "a|b|c")]
    public void WhiteSpace_IsCollapsedAsInBrowsers(string markup, string expected)
    {
        Assert.Equal(expected, string.Join('|', Text(markup).Spans.Select(static span => span.Text)));
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void Position_IsTakenOnceAlsoWhenTrimmingRemovesASpan()
    {
        var text = Text("<text>a<tspan> </tspan><tspan x=\"5\"><tspan>b</tspan></tspan>c</text>");

        Assert.Equal([null, 5, null], text.Spans.Select(static span => span.X));
    }

    [Theory]
    [Spec("SVG-001/R9")]
    [InlineData("<text/>")]
    [InlineData("<text>   </text>")]
    [InlineData("<text fill=\"none\">x</text>")]
    [InlineData("<text visibility=\"hidden\">x</text>")]
    [InlineData("<text display=\"none\">x</text>")]
    [InlineData("<text font-size=\"0\">x</text>")]
    [InlineData("<text transform=\"scale(0)\">x</text>")]
    public void NothingToShow_PaintsNothing(string markup) => Assert.Empty(Clean(markup).Commands);

    [Theory]
    [Spec("SVG-001/R9")]
    [InlineData("start", 100)]
    [InlineData("middle", 80)]
    [InlineData("end", 60)]
    public void TextAnchor_MovesTheTextByItsWidth(string anchor, double left)
    {
        // "0000" in DejaVu Sans Mono at 16.6097 px is 40 px wide.
        var size = 40 / (4 * TestFonts.DejaVuSansMono.GetAdvanceWidth(TestFonts.DejaVuSansMono.GetGlyphId('0')) / 2048.0);
        var markup = $"<text x=\"100\" y=\"50\" font-size=\"{size.ToString(CultureInfo.InvariantCulture)}\" text-anchor=\"{anchor}\">00<tspan>00</tspan></text>";

        var content = FormContent(markup, new SvgWriteOptions { Font = TestFonts.DejaVuSansMono });

        var placed = Placement().Matches(content).Select(static m => double.Parse(m.Groups["x"].Value, CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(2, placed.Length);
        Assert.Equal(left, placed[0], 3);
        Assert.Equal(left + 20, placed[1], 3);
        Assert.Contains("1 0 0 -1 ", content, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void AbsolutePositions_StartNewPiecesAndShiftsAddUp()
    {
        var advance = TestFonts.DejaVuSansMono.GetAdvanceWidth(TestFonts.DejaVuSansMono.GetGlyphId('0')) * 10 / 2048.0;

        var content = FormContent(
            "<text x=\"10\" y=\"20\" font-size=\"10\">0<tspan dx=\"3\" dy=\"2\">0</tspan><tspan x=\"50\">0</tspan><tspan y=\"60\">0</tspan>"
            + "<tspan visibility=\"hidden\">0</tspan>0</text>",
            new SvgWriteOptions { Font = TestFonts.DejaVuSansMono });

        var placed = Placement().Matches(content)
            .Select(static m => (X: double.Parse(m.Groups["x"].Value, CultureInfo.InvariantCulture), Y: double.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture)))
            .ToArray();
        var expected = new (double X, double Y)[] { (10, 20), (13 + advance, 22), (50, 22), (50 + advance, 60), (50 + (3 * advance), 60) };
        Assert.Equal(expected.Length, placed.Length);
        foreach (var (want, got) in expected.Zip(placed))
        {
            Assert.Equal(want.X, got.X, 5);
            Assert.Equal(want.Y, got.Y, 5);
        }
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void StandaloneForm_EmbedsItsFontsWithAToUnicodeMap()
    {
        var graphic = SvgDocument.Parse(Wrap("<text y=\"20\" fill-opacity=\"0.5\">Ab<tspan font-weight=\"700\">Cd</tspan></text>"));
        var options = new SvgWriteOptions { Font = DefaultFonts.Regular, BoldFont = DefaultFonts.Bold };

        var (bytes, diagnostics) = Write(graphic, options);

        Assert.Empty(diagnostics);
        var text = CosText.Latin1(bytes);
        Assert.Contains("/Font << /F1 ", text, StringComparison.Ordinal);
        Assert.Contains("/F2 ", text, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(text, "/ToUnicode "));
        Assert.Contains("NotoSans-Bold", text, StringComparison.Ordinal);
        Assert.Contains("/ca 0.5", text, StringComparison.Ordinal);
        Assert.Equal(bytes, Write(graphic, options).Bytes);
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void WriterWithoutAFont_LeavesTheTextOutWithAWarning()
    {
        var graphic = SvgDocument.Parse(Wrap("<rect width=\"5\" height=\"5\"/><text y=\"20\">Hi</text>"));
        Assert.Empty(graphic.Diagnostics);

        var (bytes, diagnostics) = Write(graphic, options: null);

        var warning = Assert.Single(diagnostics);
        Assert.Equal(("SPDF-SVG-016", DiagnosticSeverity.Warning, "/svg/text[1]"), (warning.Code, warning.Severity, warning.Path));
        Assert.Contains("SvgWriteOptions.Font", warning.FixHint, StringComparison.Ordinal);
        Assert.DoesNotContain("/Font", CosText.Latin1(bytes), StringComparison.Ordinal);

        // The overload without options writes the same file.
        var writer = new CosWriter();
        var form = SvgPdfWriter.Write(writer, graphic);
        Assert.Equal(bytes, Finish(writer, form));
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void MissingCharacters_AreLeftOutWithAWarning()
    {
        var graphic = SvgDocument.Parse(Wrap("<text y=\"20\">A\u4E2D\u200DB\U0001F600</text>"));

        var (_, diagnostics) = Write(graphic, new SvgWriteOptions { Font = Font });

        var warning = Assert.Single(diagnostics);
        Assert.Equal("SPDF-SVG-017", warning.Code);
        Assert.Contains("U+4E2D, U+1F600", warning.Message, StringComparison.Ordinal);
    }

    // Joiners, soft hyphens and variation selectors must not become the missing glyph, which preflight would refuse.
    [Fact]
    [Spec("SVG-001/R9")]
    public void InvisibleCharacters_NeedNoGlyph()
    {
        var svg = Wrap("<text y=\"40\">A\u200DB\u00ADC\uFE0FD\u2060E\uFEFF</text>");
        var document = Document(svg, new Image("chart") { Alt = "Chart" }) with { Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1] };

        var result = Pdf.Render(document with { Title = "Text", Language = "en" });

        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [Spec("SVG-001/R9")]
    [InlineData("<text font-family=\"Arial\">x</text>", "font-family")]
    [InlineData("<g letter-spacing=\"2\"><text>x</text></g>", "letter-spacing")]
    [InlineData("<text dominant-baseline=\"middle\">x</text>", "dominant-baseline")]
    [InlineData("<text stroke=\"red\">x</text>", "stroke")]
    [InlineData("<text x=\"1 2 3\">x</text>", "one position per character")]
    [InlineData("<text><tspan transform=\"scale(2)\">x</tspan></text>", "transform")]
    public void UnsupportedTextFeatures_AreListedAndTheTextIsKept(string markup, string named)
    {
        var graphic = SvgDocument.Parse(Wrap(markup));

        var warning = Assert.Single(graphic.Diagnostics);
        Assert.Equal("SPDF-SVG-011", warning.Code);
        Assert.Contains(named, warning.Message, StringComparison.Ordinal);
        Assert.IsType<SvgTextCommand>(Assert.Single(graphic.Commands));
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void TextPathAndGradients_FallBack()
    {
        var path = SvgDocument.Parse(Wrap("<text>a<textPath href=\"#p\">b</textPath></text>"));
        var gradient = SvgDocument.Parse(Wrap(
            "<linearGradient id=\"g\"><stop offset=\"0\" stop-color=\"lime\"/><stop offset=\"1\"/></linearGradient><text fill=\"url(#g)\">a</text>"));

        Assert.Equal("SPDF-SVG-010", Assert.Single(path.Diagnostics).Code);
        Assert.Equal("SPDF-SVG-011", Assert.Single(gradient.Diagnostics).Code);
        Assert.Equal(Color.Parse("#00FF00"), Assert.IsType<SvgTextCommand>(Assert.Single(gradient.Commands)).Spans[0].Fill!.Color);
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void Opacity_OfTheTextElementIsAGroup()
    {
        var group = Assert.IsType<SvgGroupCommand>(Assert.Single(Clean("<text opacity=\"0.5\">a<tspan opacity=\"0.5\">b</tspan></text>").Commands));

        var text = Assert.IsType<SvgTextCommand>(Assert.Single(group.Commands));
        Assert.Equal([1, 0.5], text.Spans.Select(static span => span.Fill!.Opacity));
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void BoundingBoxClipOnText_IsReported()
    {
        var graphic = SvgDocument.Parse(Wrap(
            "<clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect width=\"1\" height=\"1\"/></clipPath><text clip-path=\"url(#c)\">a</text>"));

        Assert.Equal("SPDF-SVG-011", Assert.Single(graphic.Diagnostics).Code);
        Assert.Null(Assert.Single(graphic.Commands).Clip);
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void Document_PaintsSvgTextInItsDefaultFontsEmbeddedOnce()
    {
        var svg = Wrap("<text x=\"0\" y=\"40\" font-size=\"20\">Umsatz <tspan font-weight=\"bold\">4.200 €</tspan></text>");

        var result = Pdf.Render(Document(svg, new Paragraph(["Umsatz ", new Strong("4.200 €")]), new Image("chart") { Alt = "Chart" }));

        Assert.Empty(result.Diagnostics);
        var bytes = CosText.Latin1(result.Pdf);
        Assert.Equal(2, Regex.Count(bytes, "/Subtype /Type0"));
        using var pdf = PdfDocument(result);
        var page = pdf.GetPage(1);
        Assert.Equal(2, Regex.Count(page.Text, "Umsatz 4.200 €"));
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void Document_PlacesSvgTextUprightWhereTheSvgSays()
    {
        // 100 × 100 units on 75 × 75 pt, at the top left of the content.
        var svg = Wrap("<text x=\"20\" y=\"60\" font-size=\"20\">H</text>", "viewBox=\"0 0 100 100\"");

        var result = Pdf.Render(Document(svg, new Image("chart") { Alt = "Chart" }));

        using var pdf = PdfDocument(result);
        var page = pdf.GetPage(1);
        var letter = Assert.Single(page.Letters);
        Assert.Equal(20 + (20 * 0.75), letter.StartBaseLine.X, 2);
        Assert.Equal(page.Height - 20 - (60 * 0.75), letter.StartBaseLine.Y, 2);
        Assert.True(letter.GlyphRectangle.Top > letter.StartBaseLine.Y, "The glyph is mirrored.");
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void WithoutADefaultFont_TheImageIsPaintedWithoutItsText()
    {
        var svg = Wrap("<rect width=\"9\" height=\"9\"/><text y=\"40\">Hi</text>");

        var result = SmartPdfRenderer.Render(Document(svg, new Image("chart") { Alt = "Chart" }), new RenderOptions().WithSvg());

        Assert.True(result.Succeeded);
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-SVG-016", "/sections/0/content/0/resourceName"), (warning.Code, warning.Path));
        Assert.StartsWith("Image 'chart' at /svg/text[1]: ", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R9")]
    public void SvgTextIsCheckedLikeTheTextOfThePage()
    {
        // PDF/UA-2 forbids private use characters, and DejaVu has one.
        var svg = Wrap("<text y=\"40\">\uF6C5</text>");
        var document = Document(svg, new Image("chart") { Alt = "Chart" }) with { Conformance = [ConformanceProfile.PdfUA2] };
        Assert.NotEqual(0, TestFonts.DejaVuSansMono.GetGlyphId(0xF6C5));

        var result = Pdf.Render(document, new RenderOptions().WithFonts(TestFonts.DejaVuSansMono));

        Assert.Contains(result.Diagnostics, static d => d.Code == "SPDF-UA-008");
    }

    private static SvgTextCommand Text(string body) => Assert.IsType<SvgTextCommand>(Assert.Single(Clean(body).Commands));

    private static (byte[] Bytes, NodeList<Diagnostic> Diagnostics) Write(SvgGraphic graphic, SvgWriteOptions? options)
    {
        var writer = new CosWriter();
        var form = SvgPdfWriter.Write(writer, graphic, options, out var diagnostics);
        return (Finish(writer, form), diagnostics);
    }

    private static byte[] Finish(CosWriter writer, CosIndirectReference form)
    {
        var catalog = writer.WriteObject(new CosDictionary { ["Type"] = new CosName("Catalog"), ["Form"] = form });
        return writer.Finish(new CosDictionary { ["Root"] = catalog }).Bytes.ToArray();
    }

    // The content stream of the form, which is the first object after the reserved one that holds text.
    private static string FormContent(string body, SvgWriteOptions options)
    {
        var writer = new CosWriter();
        var form = SvgPdfWriter.Write(writer, SvgDocument.Parse(Wrap(body)), options, out var diagnostics);
        Assert.Empty(diagnostics);
        var catalog = writer.WriteObject(new CosDictionary { ["Type"] = new CosName("Catalog"), ["Form"] = form });
        var revision = writer.Finish(new CosDictionary { ["Root"] = catalog });
        return Encoding.Latin1.GetString(PdfObjects.Stream(revision, form.ObjectNumber));
    }

    private static SmartPdf.Core.Model.PdfDocument Document(string svg, params BlockNode[] content) =>
        LayoutDocuments.Sections(new Section { Page = Page, Content = [.. content] }) with
        {
            Resources = [new("chart", ResourceSource.Inline(Encoding.UTF8.GetBytes(svg)))],
        };

    private static PageSetup Page { get; } = new()
    {
        Size = new PageSize { Width = Length.Pt(400), Height = Length.Pt(400) },
        Margin = Edges.All(Length.Pt(20)),
    };

    private static UglyToad.PdfPig.PdfDocument PdfDocument(RenderResult result) =>
        UglyToad.PdfPig.PdfDocument.Open(result.Pdf.ToArray());

    [GeneratedRegex(@"1 0 0 -1 (?<x>[\d.]+) (?<y>[\d.]+) cm\n")]
    private static partial Regex Placement();
}
