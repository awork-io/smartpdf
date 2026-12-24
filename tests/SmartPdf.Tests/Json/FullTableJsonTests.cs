using System.Text.Json;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Json;

public sealed class FullTableJsonTests
{
    private const string Json = """
        {"title":"t","language":"en","sections":[{"content":[
          {"type":"paragraph","widows":3,"orphans":1,"inlines":[{"type":"link","targetId":"sales","inlines":["Sales"]}]},
          {"type":"table","id":"sales","caption":"Sales","summary":"Sales by region","headerRows":1,"footerRows":1,"repeatFooterRows":true,
           "rows":[
             {"cells":[{"text":"Region","headerId":"region"}]},
             {"cells":[{"text":"North","headers":["region"],"verticalAlign":"Middle","border":{"width":1,"color":"#FF0000"}}]},
             {"cells":[{"content":[{"type":"paragraph","style":{"underline":true,"fontStyle":"Italic"},"text":"Total"}]}]}]}]}]}
        """;

    [Fact]
    [Spec("LAY-003/R5")]
    public void Json_ReadsEveryNewProperty()
    {
        var document = SmartPdfJson.FromJson(Json);

        var paragraph = Assert.IsType<Paragraph>(document.Sections[0].Content[0]);
        var link = Assert.IsType<Link>(paragraph.Inlines[0]);
        Assert.Equal((3, 1, "sales", null), (paragraph.Widows, paragraph.Orphans, link.TargetId, link.Uri));
        var table = Assert.IsType<Table>(document.Sections[0].Content[1]);
        Assert.Equal(new Paragraph("Sales"), table.Caption);
        Assert.Equal(("sales", "Sales by region", 1, true), (table.Id, table.Summary, table.FooterRows, table.RepeatFooterRows));
        Assert.Equal("region", table.Rows[0].Cells[0].HeaderId);
        var cell = table.Rows[1].Cells[0];
        Assert.Equal(["region"], cell.Headers!);
        Assert.Equal(VerticalAlign.Middle, cell.VerticalAlign);
        Assert.Equal(new Border { Width = Length.Pt(1), Color = Color.Rgb(255, 0, 0) }, cell.Border);
        var style = Assert.IsType<Paragraph>(table.Rows[2].Cells[0].Content[0]).Style!;
        Assert.Equal((true, FontStyle.Italic), (style.Underline, style.FontStyle));
    }

    [Fact]
    [Spec("LAY-003/R5")]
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
    [Spec("LAY-003/R5")]
    public void PlainCaption_IsWrittenAsAString()
    {
        var json = SmartPdfJson.ToJson(new PdfDocument
        {
            Title = "t",
            Language = "en",
            Sections = [new Section { Content = [new Table([new TableRow(["a"])]) { Caption = "Plain" }] }],
        });

        Assert.Contains("\"caption\":\"Plain\"", json, StringComparison.Ordinal);
        Assert.Contains("\"cells\":[\"a\"]", json, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("LAY-003/R5")]
    [InlineData(Json, true)]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"table","rows":[],"caption":{"text":"c"}}]}]}""", true)]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"paragraph","inlines":[{"type":"link","inlines":[]}]}]}]}""", false)]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"paragraph","inlines":[{"type":"link","uri":"a","targetId":"b","inlines":[]}]}]}]}""", false)]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"table","rows":[{"cells":[{"text":"a","verticalAlign":"Center"}]}]}]}]}""", false)]
    public void Schema_AllowsTheNewProperties(string json, bool valid)
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());
        using var document = JsonDocument.Parse(json);
        var errors = new List<string>();

        SchemaChecker.Check(schema.RootElement, schema.RootElement, document.RootElement, "", errors);

        Assert.Equal(valid, errors.Count == 0);
    }
}
