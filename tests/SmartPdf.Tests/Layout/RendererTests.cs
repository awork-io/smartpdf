using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Fonts;
using SmartPdf.Tests.Imaging;
using UglyToad.PdfPig;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class RendererTests
{
    private static readonly NodeList<ConformanceProfile> Both = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1];

    [Fact]
    [Spec("LAY-001/R4")]
    public void Render_ReportsEveryProblemAtItsPathWithoutThrowing()
    {
        var content = new BlockNode[]
        {
            new Paragraph([new TextRun("x") { Style = new TextStyle { FontSize = Length.Pt(-1) } }]),
            new Box([new Spacer(Length.Pt(double.NaN))]) { Style = new BoxStyle { Padding = Edges.All(Length.Pt(-4)) } },
            new Paragraph("y") { Style = new TextStyle { FontFamily = "missing" } },
            new Image("nothing") { Alt = "x" },
            new Image("broken") { Alt = "x" },
            null!,
        };
        var document = Doc(content) with { Resources = [new("broken", ResourceSource.Inline(new byte[] { 1, 2, 3 }))] };

        var result = SmartPdfRenderer.Render(document, Options);

        Assert.Equal(
            [
                ("SPDF-LAY-003", Body(0) + "/inlines/0/style/fontSize"),
                ("SPDF-LAY-003", Body(1) + "/style/padding"),
                ("SPDF-LAY-003", Body(1) + "/children/0/size"),
                ("SPDF-FNT-004", Body(2) + "/style/fontFamily"),
                ("SPDF-IMG-003", Body(3) + "/resourceName"),
                ("SPDF-IMG-003", Body(4) + "/resourceName"),
                ("SPDF-LAY-006", Body(5)),
            ],
            result.Problems());
        Assert.False(result.Succeeded);
        Assert.False(result.Pdf.IsEmpty);
        Assert.All(result.Diagnostics, static d => Assert.NotNull(d.FixHint));
    }

    [Fact]
    [Spec("LAY-001/R4")]
    public void NullValuesFromCSharp_DoNotThrow()
    {
        var result = Render(
            new Column(null!),
            new Row(null!),
            new Box(null!),
            new Paragraph([new Strong((NodeList<InlineNode>)null!), new TextRun(null!), null!]),
            new Heading(1, (NodeList<InlineNode>)null!),
            new Image(null!) { Alt = "x" });

        Assert.Equal(
            [("SPDF-LAY-006", Body(3) + "/inlines/2"), ("SPDF-IMG-003", Body(5) + "/resourceName")],
            result.Problems());
        Assert.False(result.Pdf.IsEmpty);
    }

    [Fact]
    [Spec("LAY-001/R4")]
    public void TextWithoutAnyFont_IsLeftOutAndReported()
    {
        var result = SmartPdfRenderer.Render(Doc(new Paragraph("x")));

        Assert.Equal([("SPDF-FNT-003", Body(0) + "/inlines/0")], result.Problems());
        Assert.False(result.Pdf.IsEmpty);
    }

    [Fact]
    [Spec("LAY-001/R4")]
    public void PreflightProblems_PointIntoTheDocumentAndWithholdThePdf()
    {
        var document = Doc(
            new Heading(1, "ok"),
            new Column([new Heading(3, "skipped")]),
            new Paragraph("中"),
            new Image("picture") { Alt = "" }) with
        {
            Conformance = Both,
            Resources = [new("picture", ResourceSource.Inline(TestPng.Encode(2, 2, TestPng.Gray, 8, static (_, _) => [0])))],
        };

        var result = SmartPdfRenderer.Render(document, Options);

        Assert.Equal(
            [
                ("SPDF-UA-005", Body(1) + "/children/0"),
                ("SPDF-UA-004", Body(3)),
                ("SPDF-FNT-001", Body(2) + "/inlines/0"),
            ],
            result.Problems());
        Assert.True(result.Pdf.IsEmpty);
        Assert.Single(result.Layout.Pages);
    }

    [Fact]
    [Spec("LAY-001/R4")]
    public void MissingGlyphWithoutAProfile_IsAWarning()
    {
        var result = Render(new Paragraph("中"));

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-FNT-005", DiagnosticSeverity.Warning), (diagnostic.Code, diagnostic.Severity));
        Assert.True(result.Succeeded);
    }

    [Fact]
    [Spec("LAY-001/R4")]
    public void DocumentWithoutSections_GetsOneBlankPage()
    {
        var result = SmartPdfRenderer.Render(Sections(), Options);

        Assert.Equal([("SPDF-LAY-005", "/sections")], result.Problems());
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(result.Pdf.ToArray());
        Assert.Equal(1, pdf.NumberOfPages);
    }

    [Fact]
    [Spec("LAY-001/R4")]
    public void RenderJson_ReportsInvalidJson()
    {
        var result = SmartPdfRenderer.RenderJson("""{"title":"x","language":"en","sections":[{"content":[{"type":"nope"}]}]}""");

        Assert.Equal("SPDF-JSON-001", Assert.Single(result.Diagnostics).Code);
        Assert.True(result.Pdf.IsEmpty);
        Assert.Empty(result.Layout.Pages);
    }

    [Fact]
    [Spec("LAY-001/R5")]
    public void Pdf_HoldsThePaintedTextAndTheStructure()
    {
        var document = Doc(new Heading(1, "Title"), new Paragraph(["plain ", new Strong("strong")])) with { Conformance = Both };

        var result = Clean(document);

        using var pdf = UglyToad.PdfPig.PdfDocument.Open(result.Pdf.ToArray());
        var page = pdf.GetPage(1);
        Assert.Equal(["Title", "plain", "strong"], page.GetWords().Select(static w => w.Text));
        var raw = Encoding.Latin1.GetString(result.Pdf.Span);
        Assert.Contains("/S /H1", raw, StringComparison.Ordinal);
        Assert.Contains("/S /Span", raw, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-001/R6")]
    public void CSharpAndJson_GiveTheSameBytes()
    {
        var document = Sample();

        var first = SmartPdfRenderer.Render(document, Options);
        var again = SmartPdfRenderer.Render(document, Options);
        var json = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(document), Options);

        Assert.Empty(first.Diagnostics);
        Assert.True(first.Layout.Pages.Count > 1);
        Assert.True(first.Pdf.Span.SequenceEqual(again.Pdf.Span));
        Assert.True(first.Pdf.Span.SequenceEqual(json.Pdf.Span));
        Assert.Equal(first.Layout, json.Layout);
    }

    private static Core.Model.PdfDocument Sample() => Sections(new Section
    {
        Page = Page,
        Footer = new Paragraph([new PageNumber(), "/", new PageCount()]),
        Content =
        [
            new Heading(1, "Parity"),
            new Box([new Paragraph(["a ", new Strong("b"), " ", new Emphasis("c")]), new Divider()])
            {
                Style = new BoxStyle
                {
                    Background = Color.Rgba(0, 0, 255, 40),
                    Border = new Border { Width = Length.Pt(1), Color = Color.Rgb(0, 0, 128) },
                    CornerRadius = Length.Pt(4),
                    Padding = Edges.All(Length.Mm(2)),
                },
            },
            new Row([new Image("picture") { Alt = "Picture", Width = Length.Cm(1) }, Lines("r", 3)]) { Gap = Length.In(0.1) },
            Lines("z", 10),
        ],
    }) with
    {
        Conformance = Both,
        Resources = [new("picture", ResourceSource.Inline(TestPng.Encode(4, 4, TestPng.Rgba, 8, static (_, _) => [1, 2, 3, 128])))],
    };
}
