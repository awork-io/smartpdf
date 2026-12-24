using System.Text.Json;
using System.Text.Json.Serialization;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>Reads and writes colors as hex strings.</summary>
internal sealed class ColorJsonConverter : JsonConverter<Color>
{
    public override Color Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && Color.TryParse(reader.GetString(), out var color)
            ? color
            : throw new JsonException("A color is a string \"#RRGGBB\" or \"#RRGGBBAA\".");

    public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
