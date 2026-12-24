using System.Text.Json;
using SmartPdf.Core.Json;
using Xunit;

namespace SmartPdf.Tests.Json;

public sealed class SchemaTests
{
    private static readonly string CommittedPath = Path.Combine(RepositoryLayout.Root, "schema", "smartpdf.schema.json");

    [Fact]
    [Spec("API-001/R5")]
    public void CommittedSchema_MatchesGeneratedSchema()
    {
        var generated = SmartPdfJson.CreateSchema();

        if (Environment.GetEnvironmentVariable("SMARTPDF_UPDATE_SCHEMA") == "1")
        {
            File.WriteAllText(CommittedPath, generated);
        }

        Assert.Equal(generated, File.ReadAllText(CommittedPath));
    }

    [Fact]
    [Spec("API-001/R5")]
    public void Schema_IsDeterministicAndUsesLfLineEndings()
    {
        var schema = SmartPdfJson.CreateSchema();

        Assert.Equal(schema, SmartPdfJson.CreateSchema());
        Assert.DoesNotContain('\r', schema);
        Assert.EndsWith("}\n", schema, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("API-001/R5")]
    public void Schema_DescribesEverySerializedProperty()
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());
        using var document = JsonDocument.Parse(SmartPdfJson.ToJson(SampleDocuments.Full()));
        var errors = new List<string>();

        SchemaChecker.Check(schema.RootElement, schema.RootElement, document.RootElement, "", errors);

        Assert.Empty(errors);
    }

    [Theory]
    [Spec("API-001/R5")]
    [InlineData("""{"title":"t"}""")]
    [InlineData("""{"title":"t","language":"en","extra":1}""")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"spacer","size":"3px"}]}]}""")]
    [InlineData("""{"title":"t","language":"en","sections":[{"content":[{"type":"heading","level":7,"inlines":[]}]}]}""")]
    public void Schema_RejectsInvalidDocuments(string json)
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());
        using var document = JsonDocument.Parse(json);
        var errors = new List<string>();

        SchemaChecker.Check(schema.RootElement, schema.RootElement, document.RootElement, "", errors);

        Assert.NotEmpty(errors);
    }

    [Fact]
    [Spec("API-001/R5")]
    public void Schema_RequiresWhatTheSerializerRequires()
    {
        using var schema = JsonDocument.Parse(SmartPdfJson.CreateSchema());
        var definitions = schema.RootElement.GetProperty("$defs");

        Assert.Equal(["title", "language"], Required(schema.RootElement));
        Assert.Equal(["type", "level"], Required(definitions.GetProperty("Heading")).OrderBy(Order));
        Assert.Equal(["inlines", "text"], definitions.GetProperty("Heading").GetProperty("oneOf").EnumerateArray().SelectMany(Required));
        Assert.Equal(["type", "resourceName", "alt"], Required(definitions.GetProperty("Image")).OrderBy(Order));
        Assert.Empty(Required(definitions.GetProperty("Section")));

        static int Order(string name) => name is "type" ? 0 : name is "level" or "resourceName" ? 1 : 2;
    }

    private static IEnumerable<string> Required(JsonElement schema) =>
        schema.TryGetProperty("required", out var required)
            ? required.EnumerateArray().Select(static e => e.GetString()!)
            : [];
}
