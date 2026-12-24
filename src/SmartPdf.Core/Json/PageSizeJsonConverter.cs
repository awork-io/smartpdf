using System.Text.Json;
using System.Text.Json.Serialization;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>Reads a standard size name or a width and height. Writes the name when the size has one.</summary>
internal sealed class PageSizeJsonConverter : JsonConverter<PageSize>
{
    internal static IReadOnlyList<(string Name, PageSize Size)> Named { get; } =
    [
        ("A3", PageSize.A3),
        ("A4", PageSize.A4),
        ("A5", PageSize.A5),
        ("Letter", PageSize.Letter),
        ("Legal", PageSize.Legal),
    ];

    public override PageSize Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var name = reader.GetString();
            foreach (var named in Named)
            {
                if (named.Name == name)
                {
                    return named.Size;
                }
            }
        }
        else if (reader.TokenType == JsonTokenType.StartObject)
        {
            var values = LengthObject.Read(ref reader, options, ["width", "height"]);
            if (values.Count == 2)
            {
                return new PageSize { Width = values["width"], Height = values["height"] };
            }
        }

        throw new JsonException($"A page size is one of {string.Join(", ", Named.Select(static n => n.Name))} or an object with width and height.");
    }

    public override void Write(Utf8JsonWriter writer, PageSize value, JsonSerializerOptions options)
    {
        foreach (var named in Named)
        {
            if (named.Size == value)
            {
                writer.WriteStringValue(named.Name);
                return;
            }
        }

        writer.WriteStartObject();
        writer.WriteNumber("width", value.Width.Points);
        writer.WriteNumber("height", value.Height.Points);
        writer.WriteEndObject();
    }
}
