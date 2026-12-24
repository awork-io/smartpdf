using System.Text.Json;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.Json;

public sealed class ShorthandTests
{
    [Fact]
    [Spec("API-002/R1")]
    public void Strings_AreTextRunsInInlinesAndCellsInRows()
    {
        var content = Content("""
            {"type":"paragraph","inlines":["a",{"type":"strong","inlines":["b"]},{"type":"link","uri":"https://example.com","inlines":["c"]}]},
            {"type":"table","rows":[{"cells":["d",{"content":[],"colSpan":2},""]}]}
            """);

        Assert.Equal(
            new Paragraph(["a", new Strong("b"), new Link("c") { Uri = "https://example.com" }]),
            content[0]);
        Assert.Equal(new Table([new TableRow(["d", new TableCell([]) { ColSpan = 2 }, ""])]), content[1]);
    }

    [Fact]
    [Spec("API-002/R1")]
    public void Text_StandsForOnePlainRunOrParagraph()
    {
        var content = Content("""
            {"type":"paragraph","text":"a"},
            {"text":"b","level":2,"type":"heading"},
            {"type":"list","items":[{"text":"c"}]},
            {"type":"table","rows":[{"cells":[{"text":"d","colSpan":2}]}]}
            """);
        var footer = SmartPdfJson.FromJson(
            """{"title":"t","language":"en","sections":[{"footer":{"type":"paragraph","text":"e"}}]}""").Sections[0].Footer;

        Assert.Equal(new Paragraph("a"), content[0]);
        Assert.Equal(new Heading(2, "b"), content[1]);
        Assert.Equal(new List(["c"]), content[2]);
        Assert.Equal(new Table([new TableRow([new TableCell("d") { ColSpan = 2 }])]), content[3]);
        Assert.Equal(new Paragraph("e"), footer);
    }

    [Theory]
    [Spec("API-002/R1")]
    [InlineData("""{"type":"paragraph","text":"a","inlines":["a"]}""", "")]
    [InlineData("""{"type":"paragraph","inlines":[],"text":"a"}""", "")]
    [InlineData("""{"type":"heading","level":1,"text":"a","inlines":[]}""", "")]
    [InlineData("""{"type":"list","items":[{"text":"a","content":[]}]}""", "/items/0")]
    [InlineData("""{"type":"table","rows":[{"cells":[{"text":"a","content":[]}]}]}""", "/rows/0/cells/0")]
    [InlineData("""{"type":"paragraph"}""", "")]
    [InlineData("""{"type":"table","rows":[{"cells":[{"colSpan":2}]}]}""", "/rows/0/cells/0")]
    [InlineData("""{"type":"paragraph","text":null}""", "")]
    [InlineData("""{"type":"paragraph","text":5}""", "/text")]
    [InlineData("""{"type":"paragraph","inlines":[5]}""", "/inlines/0")]
    [InlineData("""{"type":"paragraph","inlines":["a",{"type":"nope"}]}""", "/inlines/1")]
    [InlineData("""{"type":"box","children":["a"]}""", "/children/0")]
    [InlineData("""{"type":"list","items":["a"]}""", "/items/0")]
    public void AmbiguousOrMisplacedShorthand_IsReportedAtItsPath(string node, string path)
    {
        var parsed = SmartPdfJson.TryFromJson(Wrap(node), out _, out var diagnostic);

        Assert.False(parsed);
        Assert.StartsWith("/sections/0/content/0" + path, diagnostic!.Path, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("API-002/R1")]
    [InlineData("")]
    [InlineData("""{"\uD800abcdef":1}""")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"paragraph","inlines":["\uD800"]}]}]}""")]
    [InlineData("""{"inlines":["a"]""")]
    public void BrokenJson_IsADiagnosticAndNotAnException(string json)
    {
        var parsed = SmartPdfJson.TryFromJson(json, out _, out var diagnostic);

        Assert.False(parsed);
        Assert.Equal("SPDF-JSON-001", diagnostic!.Code);
    }

    [Fact]
    [Spec("API-002/R1")]
    public void ToJson_WritesStringsForPlainTextRunsAndCells()
    {
        var json = Json(
            new Paragraph(["a", new TextRun("b") { Style = new TextStyle { FontSize = 8 } }, new TextRun("c") { StyleName = "s" }]),
            new Table(
            [
                new TableRow(
                [
                    "d",
                    "",
                    new TableCell("e") { ColSpan = 2 },
                    new TableCell([new Paragraph("f") { StyleName = "s" }]),
                    new TableCell([new Paragraph(["g", "h"])]),
                    new TableCell([new Heading(2, "i")]),
                ]),
            ]));

        Assert.Contains("""["a",{"type":"text","text":"b","style":{"fontSize":8}},{""", json, StringComparison.Ordinal);
        Assert.Contains("""{"type":"text","text":"c","styleName":"s"}""", json, StringComparison.Ordinal);
        Assert.Contains("""cells":["d","",{""", json, StringComparison.Ordinal);
        Assert.Contains("""{"content":[{"type":"paragraph","inlines":["e"]}],"colSpan":2}""", json, StringComparison.Ordinal);
        Assert.Contains("""{"content":[{"type":"paragraph","inlines":["g","h"]}]}""", json, StringComparison.Ordinal);
        Assert.Contains("""{"content":[{"type":"heading","level":2,"inlines":["i"]}]}""", json, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("API-002/R1")]
    [InlineData("")]
    [InlineData("quote \" backslash \\ line\nbreak <>&' € \U0001F600 {\"type\":\"text\"}")]
    public void Shorthand_RoundTripsAnyTextAndRendersTheSameBytes(string text)
    {
        var document = LayoutDocuments.Doc(
            new Paragraph([text, new Emphasis(text)]),
            new Table([new TableRow([text, "x"])]),
            new List([text]));

        var json = SmartPdfJson.ToJson(document);

        Assert.Equal(document, SmartPdfJson.FromJson(json));
        Assert.True(SmartPdfRenderer.Render(document, LayoutDocuments.Options).Pdf.Span
            .SequenceEqual(SmartPdfRenderer.RenderJson(json, LayoutDocuments.Options).Pdf.Span));
    }

    [Fact]
    [Spec("API-002/R1")]
    public void Schema_DescribesTheShorthand()
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());

        Assert.Empty(Errors("""{"type":"paragraph","text":"a"}"""));
        Assert.Empty(Errors("""{"type":"paragraph","inlines":["a"]}"""));
        Assert.Empty(Errors("""{"type":"heading","level":1,"text":"a"}"""));
        Assert.Empty(Errors("""{"type":"list","items":[{"text":"a"}]}"""));
        Assert.Empty(Errors("""{"type":"table","rows":[{"cells":["a",{"text":"b"}]}]}"""));
        Assert.NotEmpty(Errors("""{"type":"paragraph"}"""));
        Assert.NotEmpty(Errors("""{"type":"paragraph","text":"a","inlines":[]}"""));
        Assert.NotEmpty(Errors("""{"type":"table","rows":[{"cells":[{"colSpan":2}]}]}"""));
        Assert.NotEmpty(Errors("""{"type":"box","children":["a"]}"""));

        List<string> Errors(string node)
        {
            using var document = JsonDocument.Parse(Wrap(node));
            var errors = new List<string>();
            SchemaChecker.Check(schema.RootElement, schema.RootElement, document.RootElement, "", errors);
            return errors;
        }
    }

    private static string Wrap(string nodes) => $$"""{"title":"t","language":"en","sections":[{"content":[{{nodes}}]}]}""";

    private static NodeList<BlockNode> Content(string nodes) => SmartPdfJson.FromJson(Wrap(nodes)).Sections[0].Content;

    private static string Json(params BlockNode[] content) => SmartPdfJson.ToJson(LayoutDocuments.Doc(content));
}
