using System.Text.Json;
using System.Text.Json.Serialization;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>Reads a number of points or a unit string; writes points.</summary>
internal sealed class LengthJsonConverter : JsonConverter<Length>
{
    public override Length Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetDouble(out var points) && double.IsFinite(points))
        {
            return Length.Pt(points);
        }

        if (reader.TokenType == JsonTokenType.String && Length.TryParse(reader.GetString(), out var length))
        {
            return length;
        }

        throw new JsonException("A length is a number of points or a string such as \"20mm\", \"2cm\", \"1in\" or \"12pt\".");
    }

    public override void Write(Utf8JsonWriter writer, Length value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value.Points);
}
