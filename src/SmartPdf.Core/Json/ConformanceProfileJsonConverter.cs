using System.Text.Json;
using System.Text.Json.Serialization;
using SmartPdf.Core.Conformance;

namespace SmartPdf.Core.Json;

/// <summary>
/// One standard by its name, in any case. <see cref="JsonStringEnumConverter{TEnum}"/> would also read <c>"None"</c>
/// and combinations such as <c>"PdfA2b, PdfUA1"</c>, which the schema does not list.
/// </summary>
internal sealed class ConformanceProfileJsonConverter : JsonConverter<ConformanceProfile>
{
    /// <summary>The values a document can list.</summary>
    internal static IReadOnlyList<string> Names { get; } =
        [.. Enum.GetNames<ConformanceProfile>().Where(static n => n != nameof(ConformanceProfile.None))];

    public override ConformanceProfile Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && reader.GetString() is { } name && Names.Contains(name, StringComparer.OrdinalIgnoreCase)
            ? Enum.Parse<ConformanceProfile>(name, ignoreCase: true)
            : throw new JsonException($"A conformance entry is one of {string.Join(", ", Names)}. List each standard separately.");

    public override void Write(Utf8JsonWriter writer, ConformanceProfile value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
