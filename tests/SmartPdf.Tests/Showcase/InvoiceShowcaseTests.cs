using System.Text.Json;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Fonts;
using SmartPdf.Tests.Json;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.Showcase;

public sealed class InvoiceShowcaseTests
{
    private static readonly string CorpusPath = Path.Combine(RepositoryLayout.Root, "tests", "corpus", "invoice.json");

    [Fact]
    [Spec("LAY-002/R5")]
    public void CorpusJson_IsTheCSharpDocumentAndRendersTheSameBytes()
    {
        var document = InvoiceShowcase.Create();
        if (Environment.GetEnvironmentVariable("SMARTPDF_UPDATE_CORPUS") == "1")
        {
            File.WriteAllText(CorpusPath, Indented(SmartPdfJson.ToJson(document)));
        }

        var json = File.ReadAllText(CorpusPath);

        Assert.Equal(document, SmartPdfJson.FromJson(json));
        var fromCSharp = SmartPdfRenderer.Render(document, InvoiceShowcase.Options);
        var fromJson = SmartPdfRenderer.RenderJson(json, InvoiceShowcase.Options);
        Assert.Empty(fromCSharp.Diagnostics);
        Assert.Empty(fromJson.Diagnostics);
        Assert.False(fromCSharp.Pdf.IsEmpty);
        Assert.True(fromCSharp.Pdf.Span.SequenceEqual(fromJson.Pdf.Span));
    }

    [Fact]
    [Spec("LAY-002/R5")]
    public void Invoice_HasTwoPagesWithARepeatedTableHeader()
    {
        var result = SmartPdfRenderer.Render(InvoiceShowcase.Create(), InvoiceShowcase.Options);

        Assert.Equal(2, result.Layout.Pages.Count);
        for (var page = 0; page < 2; page++)
        {
            var text = result.Text(page);
            Assert.Contains("Unit price", text);
            Assert.Equal($"Page {page + 1} of 2", text[^1]);
        }

        Assert.Contains("Total due", result.Text(1));
        Assert.Equal(2, PdfStructure.Annotations(result).Count);
        Assert.Matches(@"^Invoice@1 [^,]+\(Services@1 [^,]+,Payment terms@2 [^,]+\)$", PdfStructure.Outlines(result));
    }

    [Fact]
    [Spec("LAY-002/R5")]
    public void Schema_AcceptsTheInvoiceAndRejectsIncompleteNewNodes()
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());

        Assert.Empty(Errors(File.ReadAllText(CorpusPath)));
        Assert.NotEmpty(Errors("""{"title":"t","language":"en","sections":[{"content":[{"type":"paragraph","inlines":[{"type":"link","inlines":[]}]}]}]}"""));
        Assert.NotEmpty(Errors("""{"title":"t","language":"en","sections":[{"content":[{"type":"table"}]}]}"""));
        Assert.NotEmpty(Errors("""{"title":"t","language":"en","sections":[{"content":[{"type":"table","rows":[],"columns":["3px"]}]}]}"""));
        Assert.NotEmpty(Errors("""{"title":"t","language":"en","sections":[{"content":[{"type":"list","items":[{}]}]}]}"""));
        Assert.Empty(Errors("""{"title":"t","language":"en","sections":[{"content":[{"type":"table","rows":[],"columns":["auto","2fr","20mm",40,{"width":"1fr","align":"End"}]}]}]}"""));

        List<string> Errors(string json)
        {
            using var document = JsonDocument.Parse(json);
            var errors = new List<string>();
            SchemaChecker.Check(schema.RootElement, schema.RootElement, document.RootElement, "", errors);
            return errors;
        }
    }

    [Theory]
    [Spec("LAY-002/R5")]
    [InlineData("\"auto\"", "auto", 0, null)]
    [InlineData("\"2.5fr\"", "fraction", 2.5, null)]
    [InlineData("80", "fixed", 80, null)]
    [InlineData("\"1in\"", "fixed", 72, null)]
    [InlineData("""{"width":"1fr","align":"End"}""", "fraction", 1, TextAlign.End)]
    public void TableTrack_ReadsEveryJsonForm(string json, string kind, double value, TextAlign? align)
    {
        var document = SmartPdfJson.FromJson(
            $$"""{"title":"t","language":"en","sections":[{"content":[{"type":"table","rows":[],"columns":[{{json}}]}]}]}""");

        var track = Assert.Single(Assert.IsType<Table>(document.Sections[0].Content[0]).Columns);
        Assert.Equal((kind, value, align), (track.Kind.ToString().ToLowerInvariant(), track.Value, track.Align));
        Assert.Equal(document, SmartPdfJson.FromJson(SmartPdfJson.ToJson(document)));
    }

    [Theory]
    [Spec("LAY-002/R5")]
    [InlineData("\"px\"")]
    [InlineData("\"-1fr\"")]
    [InlineData("""{"align":"End"}""")]
    [InlineData("""{"width":"auto","other":1}""")]
    [InlineData("true")]
    public void TableTrack_ReportsOtherJsonForms(string json)
    {
        var parsed = SmartPdfJson.TryFromJson(
            $$"""{"title":"t","language":"en","sections":[{"content":[{"type":"table","rows":[],"columns":[{{json}}]}]}]}""",
            out _,
            out var diagnostic);

        Assert.False(parsed);
        Assert.StartsWith("/sections/0/content/0/columns/0", diagnostic!.Path, StringComparison.Ordinal);
    }

    private static string Indented(string json)
    {
        using var parsed = JsonDocument.Parse(json);
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        var options = new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var writer = new Utf8JsonWriter(buffer, options))
        {
            parsed.RootElement.WriteTo(writer);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan) + "\n";
    }
}
