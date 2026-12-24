using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>
/// JSON form of <see cref="PdfDocument"/>. Reading never loads external resources.
/// </summary>
public static class SmartPdfJson
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonTypeInfo<PdfDocument> Document => (JsonTypeInfo<PdfDocument>)Options.GetTypeInfo(typeof(PdfDocument));

    /// <summary>
    /// Serializes a document to compact JSON.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The JSON text.</returns>
    public static string ToJson(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return ShorthandStrings.Collapse(JsonSerializer.Serialize(document, Document));
    }

    /// <summary>
    /// Deserializes a document.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The document.</returns>
    /// <exception cref="JsonException">The text is not a valid document. Use <see cref="TryFromJson"/> to get a diagnostic instead.</exception>
    public static PdfDocument FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize(ShorthandStrings.Expand(json), Document) ?? throw new JsonException("The document must be a JSON object, not null.");
    }

    /// <summary>
    /// Deserializes a document and reports invalid input as a diagnostic.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="document">The document, if the input is valid.</param>
    /// <param name="diagnostic">The first problem, if the input is invalid.</param>
    /// <returns><see langword="true"/> if the input is valid.</returns>
    public static bool TryFromJson(
        string json,
        [NotNullWhen(true)] out PdfDocument? document,
        [NotNullWhen(false)] out Diagnostic? diagnostic)
    {
        try
        {
            document = FromJson(json);
            diagnostic = null;
            return true;
        }
        catch (JsonException exception)
        {
            var location = exception.Message.IndexOf(" Path: ", StringComparison.Ordinal);
            var path = JsonPointer.FromExceptionPath(exception.Path);
            if (exception.Data[NodeCollectionResolver.NullEntry] is string entry)
            {
                path = JsonPointer.ReplaceLast(path, entry);
            }

            document = null;
            diagnostic = new Diagnostic
            {
                Code = "SPDF-JSON-001",
                Severity = DiagnosticSeverity.Error,
                Path = path,
                Message = location < 0 ? exception.Message : exception.Message[..location],
                FixHint = "Correct the JSON at this path so that it matches schema/smartpdf.schema.json.",
                RequirementId = "API-001/R4",
            };
            return false;
        }
    }

    /// <summary>
    /// Generates the JSON Schema of the document format, as committed in <c>schema/smartpdf.schema.json</c>.
    /// </summary>
    /// <returns>The schema text with LF line endings.</returns>
    public static string CreateSchema() => new JsonSchemaGenerator(Options).Generate(typeof(PdfDocument));

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(SmartPdfJsonContext.Default.Options)
        {
            TypeInfoResolver = JsonTypeInfoResolver
                .Combine(new NodeCollectionResolver(), SmartPdfJsonContext.Default)
                .WithAddedModifier(RequireDiscriminator)
                .WithAddedModifier(ShorthandText.Accept),
        };

        options.Converters.Add(new LengthJsonConverter());
        options.Converters.Add(new ColorJsonConverter());
        options.Converters.Add(new EdgesJsonConverter());
        options.Converters.Add(new PageSizeJsonConverter());
        options.Converters.Add(new AltTextJsonConverter());
        options.Converters.Add(new TableTrackJsonConverter());
        options.Converters.Add(new JsonStringEnumConverter<ConformanceProfile>(namingPolicy: null, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<AttachmentRelationship>(namingPolicy: null, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<TextAlign>(namingPolicy: null, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<FontWeight>(namingPolicy: null, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<FontStyle>(namingPolicy: null, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<VerticalAlign>(namingPolicy: null, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<Anchor>(namingPolicy: null, allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<FacturXConformanceLevel>(namingPolicy: null, allowIntegerValues: false));
        options.MakeReadOnly();
        return options;
    }

    // Without this, a node with no "type" fails with NotSupportedException and no usable message.
    private static void RequireDiscriminator(JsonTypeInfo type)
    {
        if (type.PolymorphismOptions is not { } polymorphism)
        {
            return;
        }

        var allowed = string.Join(", ", polymorphism.DerivedTypes.Select(static d => d.TypeDiscriminator));
        type.CreateObject = () => throw new JsonException($"The \"type\" property is missing. Allowed values: {allowed}.");
    }
}
