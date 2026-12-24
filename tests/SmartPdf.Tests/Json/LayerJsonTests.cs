using System.Text.Json;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Json;

public sealed class LayerJsonTests
{
    private const string Json = """
        {"title":"t","language":"en","sections":[{
          "background":{"type":"positioned","child":{"type":"box","children":[],"style":{"background":"#1D4ED8"}},"width":"6mm","height":"297mm"},
          "foreground":{"type":"positioned","anchor":"Center","rotation":-35,"child":{"type":"paragraph","text":"DRAFT"}},
          "content":[{"type":"stack","primary":{"type":"paragraph","text":"Card"},
            "background":[{"type":"box","children":[]}],
            "foreground":[{"type":"positioned","anchor":"TopRight","x":4,"y":"1mm","child":{"type":"paragraph","inlines":["PAID"]}}]}]}]}
        """;

    [Fact]
    [Spec("LAY-004/R4")]
    public void Json_ReadsEveryNewProperty()
    {
        var section = SmartPdfJson.FromJson(Json).Sections[0];

        var background = Assert.IsType<Positioned>(section.Background);
        Assert.Equal((Anchor.TopLeft, Length.Mm(6), Length.Mm(297), 0.0), (background.Anchor, background.Width, background.Height, background.Rotation));
        var foreground = Assert.IsType<Positioned>(section.Foreground);
        Assert.Equal((Anchor.Center, -35.0, null), (foreground.Anchor, foreground.Rotation, foreground.Width));
        var stack = Assert.IsType<LayerStack>(section.Content[0]);
        Assert.Equal(new Paragraph("Card"), stack.Primary);
        Assert.IsType<Box>(Assert.Single(stack.Background));
        var badge = Assert.IsType<Positioned>(Assert.Single(stack.Foreground));
        Assert.Equal((Anchor.TopRight, Length.Pt(4), Length.Mm(1)), (badge.Anchor, badge.X, badge.Y));
    }

    [Fact]
    [Spec("LAY-004/R4")]
    public void LayerStack_IsWrittenAsStack()
    {
        var json = SmartPdfJson.ToJson(SmartPdfJson.FromJson(Json));

        Assert.Contains("\"type\":\"stack\"", json, StringComparison.Ordinal);
        Assert.Equal("SmartPdf.Core.Model.LayerStack", typeof(LayerStack).FullName);
    }

    [Fact]
    [Spec("LAY-004/R4")]
    public void Json_RoundTripsToTheSameBytes()
    {
        var document = SmartPdfJson.FromJson(Json);
        var options = new RenderOptions { DefaultFont = TestFonts.NotoSans };

        var json = SmartPdfJson.ToJson(document);

        Assert.Equal(document, SmartPdfJson.FromJson(json));
        Assert.Equal(json, SmartPdfJson.ToJson(SmartPdfJson.FromJson(json)));
        var first = SmartPdfRenderer.Render(document, options);
        Assert.Empty(first.Diagnostics);
        Assert.True(first.Pdf.Span.SequenceEqual(SmartPdfRenderer.RenderJson(json, options).Pdf.Span));
    }

    [Fact]
    [Spec("LAY-004/R4")]
    public void Json_OmitsDefaults()
    {
        var json = SmartPdfJson.ToJson(new PdfDocument
        {
            Title = "t",
            Language = "en",
            Sections = [new Section { Content = [new Positioned(new Paragraph("p"))] }],
        });

        Assert.Contains("""{"type":"positioned","child":{"type":"paragraph","inlines":["p"]}}""", json, StringComparison.Ordinal);
        Assert.DoesNotContain("background", json, StringComparison.Ordinal);
        Assert.DoesNotContain("foreground", json, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("LAY-004/R4")]
    [InlineData("""{"type":"positioned"}""")]
    [InlineData("""{"type":"stack"}""")]
    [InlineData("""{"type":"positioned","anchor":"Middle","child":{"type":"spacer","size":1}}""")]
    public void SchemaAndReader_RejectIncompleteNodes(string node)
    {
        var json = $$"""{"title":"t","language":"en","sections":[{"content":[{{node}}]}]}""";
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());
        using var document = JsonDocument.Parse(json);
        var errors = new List<string>();

        SchemaChecker.Check(schema.RootElement, schema.RootElement, document.RootElement, "", errors);

        Assert.NotEmpty(errors);
        Assert.False(SmartPdfJson.TryFromJson(json, out _, out _));
    }
}
