using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>
/// A column is <c>"auto"</c>, <c>"2fr"</c>, a length such as <c>80</c> or <c>"20mm"</c>, or
/// <c>{"width": ..., "align": "End"}</c>.
/// </summary>
internal sealed partial class TableTrackJsonConverter : JsonConverter<TableTrack>
{
    public override TableTrack Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            return ReadWidth(ref reader);
        }

        TableTrack? width = null;
        TextAlign? align = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            if (name == "width" && width is null)
            {
                width = ReadWidth(ref reader);
            }
            else if (name == "align" && align is null && reader.TokenType == JsonTokenType.String
                && Enum.GetNames<TextAlign>().Contains(reader.GetString(), StringComparer.Ordinal))
            {
                align = Enum.Parse<TextAlign>(reader.GetString()!);
            }
            else
            {
                throw Invalid();
            }
        }

        return width is { } track ? track with { Align = align } : throw Invalid();
    }

    public override void Write(Utf8JsonWriter writer, TableTrack value, JsonSerializerOptions options)
    {
        if (value.Align is { } align)
        {
            writer.WriteStartObject();
            writer.WritePropertyName("width");
            WriteWidth(writer, value);
            writer.WriteString("align", align.ToString());
            writer.WriteEndObject();
        }
        else
        {
            WriteWidth(writer, value);
        }
    }

    private static TableTrack ReadWidth(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return TableTrack.Pt(reader.GetDouble());
        }

        var text = reader.TokenType == JsonTokenType.String ? reader.GetString()! : throw Invalid();
        if (text == "auto")
        {
            return TableTrack.Auto;
        }

        if (Fraction().Match(text) is { Success: true } match)
        {
            return TableTrack.Fr(double.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture));
        }

        return Length.TryParse(text, out var length) ? TableTrack.Fixed(length) : throw Invalid();
    }

    private static void WriteWidth(Utf8JsonWriter writer, TableTrack track)
    {
        switch (track.Kind)
        {
            case TableTrackKind.Fixed:
                writer.WriteNumberValue(track.Value);
                break;
            case TableTrackKind.Fraction:
                writer.WriteStringValue(track.Value.ToString(CultureInfo.InvariantCulture) + "fr");
                break;
            default:
                writer.WriteStringValue("auto");
                break;
        }
    }

    private static JsonException Invalid() =>
        new("A column is \"auto\", \"1fr\", a length such as 80 or \"20mm\", or {\"width\": ..., \"align\": \"End\"}.");

    [GeneratedRegex(@"\A([0-9]+(?:\.[0-9]+)?)fr\z")]
    private static partial Regex Fraction();
}
