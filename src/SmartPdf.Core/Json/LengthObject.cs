using System.Text.Json;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>Reads a JSON object whose properties are all lengths.</summary>
internal static class LengthObject
{
    private static readonly LengthJsonConverter Converter = new();

    internal static Dictionary<string, Length> Read(ref Utf8JsonReader reader, JsonSerializerOptions options, scoped ReadOnlySpan<string> names)
    {
        var values = new Dictionary<string, Length>(StringComparer.Ordinal);
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString()!;
            if (!names.Contains(name) || values.ContainsKey(name))
            {
                throw new JsonException($"Unknown or duplicate property '{name}'. Allowed: {string.Join(", ", names)}.");
            }

            reader.Read();
            values.Add(name, Converter.Read(ref reader, typeof(Length), options));
        }

        return values;
    }
}
