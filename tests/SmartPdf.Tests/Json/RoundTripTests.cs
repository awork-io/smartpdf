using System.Text.Json;
using System.Text.Json.Serialization;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Json;
using SmartPdf.Core.Model;
using Xunit;

namespace SmartPdf.Tests.Json;

public sealed class RoundTripTests
{
    private const string Minimal = """{"title":"t","language":"en"}""";

    [Fact]
    [Spec("API-001/R4")]
    public void FullDocument_RoundTripsLosslessly()
    {
        var document = SampleDocuments.Full();

        var json = SmartPdfJson.ToJson(document);
        var parsed = SmartPdfJson.FromJson(json);

        Assert.Equal(document, parsed);
        Assert.Equal(document.GetHashCode(), parsed.GetHashCode());
        Assert.Equal(json, SmartPdfJson.ToJson(parsed));
    }

    [Fact]
    [Spec("API-001/R4")]
    public void FullDocument_UsesEveryNodeType()
    {
        // Keeps the round-trip sample complete when a node type is added.
        var json = SmartPdfJson.ToJson(SampleDocuments.Full());
        var discriminators =
            from type in new[] { typeof(BlockNode), typeof(InlineNode), typeof(ResourceSource) }
            from derived in type.GetCustomAttributes(typeof(JsonDerivedTypeAttribute), inherit: false).Cast<JsonDerivedTypeAttribute>()
            select (string)derived.TypeDiscriminator!;
        var concrete = typeof(BlockNode).Assembly.GetExportedTypes().Count(static t => !t.IsAbstract
            && (t.IsSubclassOf(typeof(BlockNode)) || t.IsSubclassOf(typeof(InlineNode)) || t.IsSubclassOf(typeof(ResourceSource))));

        Assert.Equal(concrete, discriminators.Count());
        Assert.All(discriminators, d => Assert.Contains($"\"type\":\"{d}\"", json, StringComparison.Ordinal));
    }

    [Fact]
    [Spec("API-001/R4")]
    public void AbsentProperties_KeepTheirDefaults()
    {
        var parsed = SmartPdfJson.FromJson(Minimal);
        var section = SmartPdfJson.FromJson("""{"title":"t","language":"en","sections":[{}]}""").Sections[0];
        var page = SmartPdfJson.FromJson("""{"title":"t","language":"en","sections":[{"page":{}}]}""").Sections[0].Page;

        Assert.Equal(new PdfDocument { Title = "t", Language = "en" }, parsed);
        Assert.Empty(parsed.Sections);
        Assert.Empty(parsed.Resources);
        Assert.Equal(new Section(), section);
        Assert.Equal(new PageSetup(), page);
    }

    [Fact]
    [Spec("API-001/R4")]
    public void Lengths_AcceptNumbersAndUnitStrings()
    {
        var page = SmartPdfJson.FromJson(
            """{"title":"t","language":"en","sections":[{"page":{"size":"A5","margin":{"top":12,"left":"1in","right":"20mm","bottom":"2cm"}}}]}""")
            .Sections[0].Page;
        var uniform = SmartPdfJson.FromJson("""{"title":"t","language":"en","sections":[{"page":{"margin":"10mm"}}]}""")
            .Sections[0].Page;

        Assert.Equal(PageSize.A5, page.Size);
        Assert.Equal(new Edges { Top = Length.Pt(12), Left = Length.In(1), Right = Length.Mm(20), Bottom = Length.Cm(2) }, page.Margin);
        Assert.Equal(Edges.All(Length.Mm(10)), uniform.Margin);
    }

    [Theory]
    [Spec("API-001/R4")]
    [Spec("API-001/R5")]
    [InlineData(0.00001, "0.00001fr")]
    [InlineData(0.000000125, "0.000000125fr")]
    [InlineData(1e21, "1000000000000000000000fr")]
    [InlineData(2.5, "2.5fr")]
    public void FractionWeights_AreWrittenWithoutAnExponent(double weight, string expected)
    {
        var table = new Table([new TableRow(["a"])]) { Columns = [TableTrack.Fr(weight)] };
        var document = new PdfDocument { Title = "t", Language = "en", Sections = [new Section { Content = [table] }] };

        var json = SmartPdfJson.ToJson(document);

        Assert.Contains($"\"{expected}\"", json, StringComparison.Ordinal);
        Assert.Equal(document, SmartPdfJson.FromJson(json));
        Assert.Empty(SchemaErrors(json));
    }

    [Theory]
    [Spec("API-001/R4")]
    [Spec("API-001/R5")]
    [InlineData("\"None\"")]
    [InlineData("\"PdfA2b, PdfUA1\"")]
    [InlineData("\"PdfA2b,PdfUA1\"")]
    [InlineData("\" PdfA2b\"")]
    [InlineData("\"1\"")]
    [InlineData("1")]
    [InlineData("null")]
    public void Conformance_AcceptsOnlyTheNamesOfTheSchema(string item)
    {
        var json = $$"""{"title":"t","language":"en","conformance":[{{item}}]}""";

        Assert.False(SmartPdfJson.TryFromJson(json, out _, out var diagnostic));
        Assert.Equal(("SPDF-JSON-001", "/conformance/0"), (diagnostic.Code, diagnostic.Path));
        Assert.NotEmpty(SchemaErrors(json));
    }

    [Fact]
    [Spec("API-001/R4")]
    public void CombinedConformanceFlags_AreListedOneByOne()
    {
        var document = new PdfDocument
        {
            Title = "t",
            Language = "en",
            Conformance = [ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1, ConformanceProfile.None],
        };

        var json = SmartPdfJson.ToJson(document);

        Assert.Equal([ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1], document.Conformance);
        Assert.Contains("\"conformance\":[\"PdfA2b\",\"PdfUA1\"]", json, StringComparison.Ordinal);
        Assert.Equal(document, SmartPdfJson.FromJson(json));
        Assert.Empty(SchemaErrors(json));
    }

    private static List<string> SchemaErrors(string json)
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());
        using var instance = JsonDocument.Parse(json);
        var errors = new List<string>();
        SchemaChecker.Check(schema.RootElement, schema.RootElement, instance.RootElement, "", errors);
        return errors;
    }

    [Fact]
    [Spec("API-001/R4")]
    public void PageBreakAndFontWeight_RoundTrip()
    {
        const string Json = """{"title":"t","language":"en","sections":[{"content":[{"type":"pageBreak"},{"type":"paragraph","text":"x","style":{"weight":"Bold"}}]}]}""";

        var document = SmartPdfJson.FromJson(Json);

        Assert.Equal(new PageBreak(), document.Sections[0].Content[0]);
        Assert.Equal(FontWeight.Bold, Assert.IsType<Paragraph>(document.Sections[0].Content[1]).Style!.Weight);
        var written = SmartPdfJson.ToJson(document);
        Assert.Contains("\"type\":\"pageBreak\"", written, StringComparison.Ordinal);
        Assert.Contains("\"weight\":\"Bold\"", written, StringComparison.Ordinal);
        Assert.Equal(document, SmartPdfJson.FromJson(written));
        Assert.False(SmartPdfJson.TryFromJson(Json.Replace("\"Bold\"", "700", StringComparison.Ordinal), out _, out _));
    }

    [Fact]
    [Spec("API-001/R4")]
    public void TypeDiscriminator_MayComeLast()
    {
        var content = SmartPdfJson.FromJson(
            """{"title":"t","language":"en","sections":[{"content":[{"level":2,"inlines":[{"text":"x","type":"text"}],"type":"heading"}]}]}""")
            .Sections[0].Content;

        Assert.Equal(new Heading(2, "x"), content[0]);
    }

    [Theory]
    [Spec("API-001/R4")]
    [InlineData("""{"language":"en"}""", "")]
    [InlineData("""{"title":null,"language":"en"}""", "/title")]
    [InlineData("""{"title":"t","language":"en","titel":"x"}""", "/titel")]
    [InlineData("""{"title":"t","title":"u","language":"en"}""", "/title")]
    [InlineData("""{"title":"t","language":"en","sections":null}""", "/sections")]
    [InlineData("""{"title":"t","language":"en","sections":[null,{}]}""", "/sections/0")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"box","children":[null]}]}]}""", "/sections/0/content/0/children/0")]
    [InlineData("""{"title":"t","language":"en","conformance":[1]}""", "/conformance/0")]
    [InlineData("""{"title":"t","language":"en","resources":{"a.b":{"type":"ftp"}}}""", "/resources/a.b")]
    [InlineData("""{"title":"t","language":"en","resources":{"a/b":null,"c":{"type":"external","location":"x"}}}""", "/resources/a~1b")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"inlines":[]}]}]}""", "/sections/0/content/0")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"table"}]}]}""", "/sections/0/content/0")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"paragraph"}]}]}""", "/sections/0/content/0")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"paragraph","inlines":[1]}]}]}""", "/sections/0/content/0/inlines/0")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"image","resourceName":"a"}]}]}""", "/sections/0/content/0")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"spacer","size":"3px"}]}]}""", "/sections/0/content/0/size")]
    [InlineData("""{"title":"t","language":"en","sections":[{"page":{"size":"B9"}}]}""", "/sections/0/page/size")]
    [InlineData("""{"title":"t","language":"en","sections":[{"page":{"size":{"width":1}}}]}""", "/sections/0/page/size")]
    [InlineData("""{"title":"t","language":"en","sections":[{"page":{"margin":{"tpo":1}}}]}""", "/sections/0/page/margin")]
    [InlineData("""{"title":"t",""", null)]
    [InlineData("null", "")]
    public void InvalidInput_IsReportedAsDiagnostic(string json, string? path)
    {
        var parsed = SmartPdfJson.TryFromJson(json, out var document, out var diagnostic);

        Assert.False(parsed);
        Assert.Null(document);
        Assert.NotNull(diagnostic);
        Assert.Equal("SPDF-JSON-001", diagnostic.Code);
        Assert.Equal("API-001/R4", diagnostic.RequirementId);
        Assert.NotEmpty(diagnostic.Message);
        if (path is not null)
        {
            Assert.Equal(path, diagnostic.Path);
        }

        Assert.Throws<JsonException>(() => SmartPdfJson.FromJson(json));
    }

    [Fact]
    [Spec("API-001/R4")]
    public void ValidInput_ReturnsDocumentWithoutDiagnostic()
    {
        Assert.True(SmartPdfJson.TryFromJson(Minimal, out var document, out var diagnostic));
        Assert.Equal("t", document.Title);
        Assert.Null(diagnostic);
    }
}
