using System.Text.Json;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Document;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.Json;

public sealed class FormAndFacturXJsonTests
{
    [Fact]
    [Spec("DOC-003/R5")]
    public void Forms_RoundTripAndRenderTheSameBytes()
    {
        var document = LayoutDocuments.Doc(
            new TextField("name") { Label = "Name", Value = "Ada", Placeholder = "Your name", Width = Length.Pt(120), Height = Length.Pt(30), ReadOnly = true, Required = true, MaxLength = 20 },
            new TextField("notes") { Label = "Notes", Multiline = true },
            new CheckBox("agree") { Label = "I agree", Checked = true, Size = Length.Pt(12), ReadOnly = true },
            new Dropdown("country") { Label = "Country", Options = ["Germany", "Austria"], Selected = "Austria", Width = Length.Pt(100), Height = Length.Pt(30), ReadOnly = true })
            with
        { Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1] };

        AssertParity(document);
    }

    [Fact]
    [Spec("DOC-003/R5")]
    public void Forms_HaveAShortJsonForm()
    {
        var document = SmartPdfJson.FromJson("""
            {"title":"t","language":"en","sections":[{"content":[
              {"type":"textField","name":"a"},
              {"type":"checkBox","name":"b"},
              {"type":"dropdown","name":"c"}]}]}
            """);

        Assert.Equal(
            [new TextField("a"), new CheckBox("b"), new Dropdown("c")],
            document.Sections[0].Content);
        Assert.Empty(((Dropdown)document.Sections[0].Content[2]).Options);
    }

    [Theory]
    [Spec("DOC-003/R5")]
    [InlineData("""{"type":"textField"}""")]
    [InlineData("""{"type":"textField","name":"a","checked":true}""")]
    [InlineData("""{"type":"dropdown","name":"a","options":[null]}""")]
    public void InvalidFields_AreInvalidJson(string field)
    {
        var json = $$"""{"title":"t","language":"en","sections":[{"content":[{{field}}]}]}""";

        Assert.False(SmartPdfJson.TryFromJson(json, out _, out var diagnostic));
        Assert.StartsWith("/sections/0/content/0", diagnostic.Path, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-003/R5")]
    public void FacturX_RoundTripsAndRendersTheSameBytes()
    {
        var document = FacturXTests.Invoice();

        var json = SmartPdfJson.ToJson(document);

        Assert.Contains(
            """
            "facturX":{"conformanceLevel":"EN16931","documentFileName":"factur-x.xml","version":"1.0","documentType":"INVOICE"}
            """,
            json,
            StringComparison.Ordinal);
        AssertParity(document);
    }

    [Fact]
    [Spec("DOC-003/R5")]
    public void FacturX_HasDefaultsAndRequiresTheLevel()
    {
        var document = SmartPdfJson.FromJson("""{"title":"t","language":"en","facturX":{"conformanceLevel":"basicWL"}}""");

        Assert.Equal(new FacturXMetadata { ConformanceLevel = FacturXConformanceLevel.BasicWL }, document.FacturX);
        Assert.False(SmartPdfJson.TryFromJson("""{"title":"t","language":"en","facturX":{}}""", out _, out var diagnostic));
        Assert.StartsWith("/facturX", diagnostic.Path, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-003/R5")]
    public void Schema_DescribesTheNewNodes()
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());
        var definitions = schema.RootElement.GetProperty("$defs");

        Assert.Equal(["type", "name"], Required(definitions.GetProperty("TextField")).Order(StringComparer.Ordinal).Reverse());
        Assert.Equal(["type", "name"], Required(definitions.GetProperty("CheckBox")).Order(StringComparer.Ordinal).Reverse());
        Assert.Equal(["type", "name"], Required(definitions.GetProperty("Dropdown")).Order(StringComparer.Ordinal).Reverse());
        Assert.Equal(["conformanceLevel"], Required(definitions.GetProperty("FacturXMetadata")));
        Assert.Equal(
            ["Minimum", "BasicWL", "Basic", "EN16931", "Extended", "XRechnung"],
            definitions.GetProperty("FacturXConformanceLevel").GetProperty("enum").EnumerateArray().Select(static e => e.GetString()!));

        static IEnumerable<string> Required(JsonElement schema) => schema.GetProperty("required").EnumerateArray().Select(static e => e.GetString()!);
    }

    private static void AssertParity(PdfDocument document)
    {
        var json = SmartPdfJson.ToJson(document);
        Assert.Equal(document, SmartPdfJson.FromJson(json));
        Assert.Equal(json, SmartPdfJson.ToJson(SmartPdfJson.FromJson(json)));

        var fromCSharp = SmartPdfRenderer.Render(document, LayoutDocuments.Options);
        var fromJson = SmartPdfRenderer.RenderJson(json, LayoutDocuments.Options);

        Assert.Empty(fromCSharp.Diagnostics);
        Assert.NotEmpty(fromCSharp.Pdf.ToArray());
        Assert.Equal(fromCSharp.Pdf.ToArray(), fromJson.Pdf.ToArray());
    }
}
