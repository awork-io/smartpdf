using System.Text.Json;
using System.Text.Json.Serialization;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>Reads one length for all sides or an object per side. Writes one length when all sides are equal.</summary>
internal sealed class EdgesJsonConverter : JsonConverter<Edges>
{
    public override Edges Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            return Edges.All(new LengthJsonConverter().Read(ref reader, typeof(Length), options));
        }

        var sides = LengthObject.Read(ref reader, options, ["top", "right", "bottom", "left"]);
        return new Edges
        {
            Top = sides.GetValueOrDefault("top"),
            Right = sides.GetValueOrDefault("right"),
            Bottom = sides.GetValueOrDefault("bottom"),
            Left = sides.GetValueOrDefault("left"),
        };
    }

    public override void Write(Utf8JsonWriter writer, Edges value, JsonSerializerOptions options)
    {
        if (value == Edges.All(value.Top))
        {
            writer.WriteNumberValue(value.Top.Points);
            return;
        }

        writer.WriteStartObject();
        writer.WriteNumber("top", value.Top.Points);
        writer.WriteNumber("right", value.Right.Points);
        writer.WriteNumber("bottom", value.Bottom.Points);
        writer.WriteNumber("left", value.Left.Points);
        writer.WriteEndObject();
    }
}
