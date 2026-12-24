using System.Text.Json;
using System.Text.Json.Serialization;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>Reads and writes a description string, or <c>{"decorative": true}</c>.</summary>
internal sealed class AltTextJsonConverter : JsonConverter<AltText>
{
    public override AltText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString()!;
        }

        if (reader.TokenType == JsonTokenType.StartObject
            && reader.Read() && reader.TokenType == JsonTokenType.PropertyName && reader.ValueTextEquals("decorative")
            && reader.Read() && reader.TokenType == JsonTokenType.True
            && reader.Read() && reader.TokenType == JsonTokenType.EndObject)
        {
            return AltText.Decorative;
        }

        throw new JsonException("Alternative text is a string or {\"decorative\": true}.");
    }

    public override void Write(Utf8JsonWriter writer, AltText value, JsonSerializerOptions options)
    {
        if (value.Text is { } text)
        {
            writer.WriteStringValue(text);
            return;
        }

        writer.WriteStartObject();
        writer.WriteBoolean("decorative", true);
        writer.WriteEndObject();
    }
}
