using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class NamedStyleTests
{
    private static readonly Color Red = Color.Rgb(200, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 120, 0);

    private static readonly StyleMap Styles =
    [
        new("big", new TextStyle { FontSize = 16, Color = Red }),
        new("green", new TextStyle { Color = Green }),
    ];

    [Fact]
    [Spec("API-002/R3")]
    public void NamedStyle_WinsOverThemeAndTableStyleAndLosesToTheOwnStyle()
    {
        var document = Styled(new Table(
        [
            new TableRow([new TableCell([new Paragraph("x") { StyleName = "big", Style = new TextStyle { Color = Green } }])]),
        ])
        {
            Style = new TableStyle { Text = new TextStyle { FontSize = 8, LineHeight = 1.5 } },
        });

        var box = Clean(document).Box(0, Body(0) + "/rows/0/cells/0/content/0");

        Assert.Equal((Length.Pt(16), Green, 1.5), (box.Style!.FontSize, box.Style.Color, box.Style.LineHeight));
    }

    [Fact]
    [Spec("API-002/R3")]
    public void EveryTextNode_TakesANamedStyle()
    {
        var document = Styled(
            new Heading(1, "h") { StyleName = "big" },
            new Paragraph(
            [
                new TextRun("run") { StyleName = "green" },
                new Strong("strong") { StyleName = "green" },
                new Emphasis("emphasis") { StyleName = "green" },
                new Link("link") { Uri = "https://example.com", StyleName = "green" },
                new TextRun("own") { StyleName = "green", Style = new TextStyle { Color = Red } },
            ]));

        var fragments = Paginator.Layout(document, Options, new DiagnosticBag());

        var heading = Assert.IsType<TextFragment>(fragments.Pages[0].Body[0]);
        Assert.Equal((Length.Pt(16), Red), (heading.Style.FontSize, heading.Style.Color));
        var spans = Assert.IsType<TextFragment>(fragments.Pages[0].Body[1]).Lines.SelectMany(static l => l.Spans);
        Assert.Equal([Green, Green, Green, Green, Red], spans.Select(static s => s.Color));
    }

    [Fact]
    [Spec("API-002/R3")]
    public void UnknownStyleName_IsReportedAtItsPathAndTheTextIsStillPainted()
    {
        var document = Styled(
            new Heading(1, "h") { StyleName = "nope" },
            new Paragraph([new TextRun("a") { StyleName = "nope" }, new Strong("b") { StyleName = "nope" }]) { StyleName = "nope" });

        var result = SmartPdfRenderer.Render(document, Options);

        Assert.Equal(
            [
                ("SPDF-STY-001", Body(0) + "/styleName"),
                ("SPDF-STY-001", Body(1) + "/styleName"),
                ("SPDF-STY-001", Body(1) + "/inlines/0/styleName"),
                ("SPDF-STY-001", Body(1) + "/inlines/1/styleName"),
            ],
            result.Problems());
        Assert.All(result.Diagnostics, static d => Assert.Equal("API-002/R3", d.RequirementId));
        Assert.Equal(["h", "ab"], result.Text(0));
    }

    [Fact]
    [Spec("API-002/R3")]
    public void BadValueInANamedStyle_PointsIntoTheTheme()
    {
        var document = Styled(new Paragraph("x") { StyleName = "a/b" }) with
        {
            Theme = new Theme { Styles = [new("a/b", new TextStyle { FontSize = -1 })] },
        };

        var result = SmartPdfRenderer.Render(document, Options);

        Assert.Equal([("SPDF-LAY-003", "/theme/styles/a~1b/fontSize")], result.Problems());
    }

    [Fact]
    [Spec("API-002/R3")]
    public void Styles_CompareByContentAndRoundTripThroughJson()
    {
        var document = Styled(new Paragraph("x") { StyleName = "big" });

        var parsed = SmartPdfJson.FromJson(SmartPdfJson.ToJson(document));

        Assert.Equal(document, parsed);
        Assert.Equal(document.GetHashCode(), parsed.GetHashCode());
        Assert.Equal(Styles["big"], parsed.Theme!.Styles["big"]);
        Assert.NotEqual(new Theme { Styles = Styles }, new Theme());
        Assert.Throws<ArgumentException>(static () => StyleMap.Create([new("a", new TextStyle()), new("a", new TextStyle())]));
        Assert.True(Clean(document).Pdf.Span.SequenceEqual(Clean(parsed).Pdf.Span));
    }

    [Fact]
    [Spec("API-002/R3")]
    public void NullStyleInJson_IsReportedAtItsName()
    {
        var parsed = SmartPdfJson.TryFromJson("""{"title":"t","language":"en","theme":{"styles":{"a":null}}}""", out _, out var diagnostic);

        Assert.False(parsed);
        Assert.Equal("/theme/styles/a", diagnostic!.Path);
    }

    private static PdfDocument Styled(params BlockNode[] content) => Doc(content) with
    {
        Theme = new Theme { Text = new TextStyle { FontSize = 10 }, Paragraph = new TextStyle { Color = Green }, Styles = Styles },
    };
}
