using System.Text.Encodings.Web;
using System.Text.Json;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Tests.Json;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.Showcase;

public sealed class ExecutiveReportShowcaseTests
{
    private static readonly string CorpusPath = Path.Combine(RepositoryLayout.Root, "tests", "corpus", "executive-report.json");

    [Fact]
    [Spec("LAY-002/R5")]
    public void CorpusJson_IsTheCSharpDocumentAndRendersTheSameBytes()
    {
        var document = ExecutiveReportShowcase.Create();
        if (Environment.GetEnvironmentVariable("SMARTPDF_UPDATE_CORPUS") == "1")
        {
            File.WriteAllText(CorpusPath, Indented(SmartPdfJson.ToJson(document)));
        }

        var json = File.ReadAllText(CorpusPath);

        Assert.Equal(document, SmartPdfJson.FromJson(json));
        var fromCSharp = SmartPdfRenderer.Render(document, ExecutiveReportShowcase.Options);
        var fromJson = SmartPdfRenderer.RenderJson(json, ExecutiveReportShowcase.Options);
        Assert.Empty(fromCSharp.Diagnostics);
        Assert.Empty(fromJson.Diagnostics);
        Assert.False(fromCSharp.Pdf.IsEmpty);
        Assert.True(fromCSharp.Pdf.Span.SequenceEqual(fromJson.Pdf.Span));
    }

    [Fact]
    [Spec("LAY-002/R4")]
    [Spec("LAY-002/R5")]
    public void Report_HasTwoPagesWithARunningHeaderFooterAndBookmarks()
    {
        var result = SmartPdfRenderer.Render(ExecutiveReportShowcase.Create(), ExecutiveReportShowcase.Options);

        Assert.Equal(2, result.Layout.Pages.Count);
        for (var page = 0; page < 2; page++)
        {
            var text = result.Text(page);
            Assert.Contains("MERIDIAN CLOUD", text);
            Assert.Contains("Customers", text); // The table header repeats.
            Assert.Equal($"Page {page + 1} of 2", text[^1]);
        }

        Assert.Contains("DACH", result.Text(0));
        Assert.Contains("Total", result.Text(1));
        Assert.Equal(2, PdfStructure.Annotations(result).Count);
        Assert.Matches(
            @"^Q4 Executive Report@1 [^,]+\(Executive summary@1 [^,]+,Regional performance@1 [^,]+,"
            + @"Where recurring revenue comes from@2 [^,]+,Key strategic initiatives@2 [^,]+,Outlook for Q1 2027@2 [^,]+\)$",
            PdfStructure.Outlines(result));
    }

    [Fact]
    [Spec("LAY-002/R5")]
    public void Schema_AcceptsTheReport()
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());
        using var document = JsonDocument.Parse(File.ReadAllText(CorpusPath));
        var errors = new List<string>();

        SchemaChecker.Check(schema.RootElement, schema.RootElement, document.RootElement, "", errors);

        Assert.Empty(errors);
    }

    private static string Indented(string json)
    {
        using var parsed = JsonDocument.Parse(json);
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        var options = new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var writer = new Utf8JsonWriter(buffer, options))
        {
            parsed.RootElement.WriteTo(writer);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan) + "\n";
    }
}
