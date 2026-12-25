using System.Text.Json;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Json;

public sealed class TruncationAndClipJsonTests
{
    private const string Json = """
        {"title":"t","language":"en","sections":[{"content":[
          {"type":"box","style":{"width":120,"cornerRadius":6,"clip":true},"children":[
            {"type":"paragraph","maxLines":1,"text":"A title that is far too long for a box this narrow"}]}]}]}
        """;

    [Fact]
    [Spec("LAY-005/R4")]
    public void Json_ReadsMaxLinesAndClip()
    {
        var box = Assert.IsType<Box>(SmartPdfJson.FromJson(Json).Sections[0].Content[0]);

        Assert.True(box.Style!.Clip);
        Assert.Equal(1, Assert.IsType<Paragraph>(box.Children[0]).MaxLines);
    }

    [Fact]
    [Spec("LAY-005/R4")]
    public void Json_RoundTripsToTheSameBytes()
    {
        var document = SmartPdfJson.FromJson(Json);
        var options = new RenderOptions { DefaultFont = TestFonts.NotoSans };

        var json = SmartPdfJson.ToJson(document);

        Assert.Contains("\"maxLines\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"clip\":true", json, StringComparison.Ordinal);
        Assert.Equal(document, SmartPdfJson.FromJson(json));
        var first = SmartPdfRenderer.Render(document, options);
        Assert.Empty(first.Diagnostics);
        Assert.True(first.Pdf.Span.SequenceEqual(SmartPdfRenderer.RenderJson(json, options).Pdf.Span));
    }

    [Fact]
    [Spec("LAY-005/R4")]
    public void Json_OmitsDefaults()
    {
        var json = SmartPdfJson.ToJson(new PdfDocument
        {
            Title = "t",
            Language = "en",
            Sections = [new Section { Content = [new Box([new Paragraph("p")]) { Style = new BoxStyle { Width = 10 } }] }],
        });

        Assert.DoesNotContain("clip", json, StringComparison.Ordinal);
        Assert.DoesNotContain("maxLines", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"type":"paragraph","text":"p","maxLines":2}""", true)]
    [InlineData("""{"type":"paragraph","text":"p","maxLines":0}""", false)]
    [InlineData("""{"type":"box","children":[],"style":{"clip":true}}""", true)]
    [InlineData("""{"type":"box","children":[],"style":{"clip":"yes"}}""", false)]
    [Spec("LAY-005/R4")]
    public void Schema_DescribesMaxLinesAndClip(string block, bool valid)
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());
        using var document = JsonDocument.Parse($$"""{"title":"t","language":"en","sections":[{"content":[{{block}}]}]}""");
        var errors = new List<string>();

        SchemaChecker.Check(schema.RootElement, schema.RootElement, document.RootElement, "$", errors);

        Assert.Equal(valid, errors.Count == 0);
    }
}
