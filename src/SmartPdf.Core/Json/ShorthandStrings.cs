using System.Buffers;
using System.Text;
using System.Text.Json;

namespace SmartPdf.Core.Json;

/// <summary>
/// A plain string in <c>"inlines"</c> is a text run, one in <c>"cells"</c> is a cell and one as <c>"caption"</c> is the
/// paragraph of a table caption. Each is the same record as its object form, so this works on the JSON text alone.
/// </summary>
internal static class ShorthandStrings
{
    private const string Inlines = "inlines";
    private const string Cells = "cells";

    /// <summary>The only property whose shorthand string is not an item of an array.</summary>
    internal const string Caption = "caption";

    /// <summary>
    /// Writes each shorthand string as the object it stands for. Array positions stay, so error paths do too.
    /// Text that is not JSON is returned as it is, for the deserializer to report.
    /// </summary>
    internal static string Expand(string json)
    {
        var utf8 = Encoding.UTF8.GetBytes(json);
        var reader = new Utf8JsonReader(utf8);

        // For each open object or array, what to put in front of a string that is one of its items.
        var open = new Stack<byte[]?>();
        byte[]? next = null;
        var caption = false;
        MemoryStream? expanded = null;
        var copied = 0;
        try
        {
            while (reader.Read())
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.PropertyName:
                        next = reader.ValueTextEquals(Inlines) ? """{"type":"text","text":"""u8.ToArray()
                            : reader.ValueTextEquals(Cells) ? """{"text":"""u8.ToArray()
                            : null;
                        caption = reader.ValueTextEquals(Caption);
                        continue;
                    case JsonTokenType.StartArray:
                        open.Push(next);
                        break;
                    case JsonTokenType.StartObject:
                        open.Push(null);
                        break;
                    case JsonTokenType.EndArray or JsonTokenType.EndObject:
                        open.Pop();
                        break;
                    case JsonTokenType.String when open.TryPeek(out var prefix) && (caption || prefix is not null):
                        var start = (int)reader.TokenStartIndex;
                        var length = reader.ValueSpan.Length + 2;
                        expanded ??= new MemoryStream(utf8.Length * 2);
                        expanded.Write(utf8, copied, start - copied);
                        expanded.Write(caption ? """{"text":"""u8 : prefix);
                        expanded.Write(utf8, start, length);
                        expanded.WriteByte((byte)'}');
                        copied = start + length;
                        break;
                }

                next = null;
                caption = false;
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // InvalidOperationException: a property name with an unpaired surrogate escape.
            return json;
        }

        if (expanded is null)
        {
            return json;
        }

        expanded.Write(utf8, copied, utf8.Length - copied);
        return Encoding.UTF8.GetString(expanded.GetBuffer(), 0, (int)expanded.Length);
    }

    /// <summary>
    /// Writes text runs without styles, and cells and captions that only hold one such run, as their text. Every other
    /// value is copied as the serializer wrote it, escapes included.
    /// </summary>
    internal static string Collapse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var buffer = new ArrayBufferWriter<byte>(json.Length);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            Write(writer, document.RootElement, list: null);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    // "list" is the name of the property whose array the value is in.
    private static void Write(Utf8JsonWriter writer, JsonElement value, string? list)
    {
        if (list == Inlines && RunText(value) is { } run)
        {
            writer.WriteRawValue(run.GetRawText());
        }
        else if (list == Cells && CellText(value) is { } cell)
        {
            writer.WriteRawValue(cell.GetRawText());
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in value.EnumerateObject())
            {
                writer.WritePropertyName(property.Name);
                if (property.Name == Caption && CaptionText(property.Value) is { } title)
                {
                    writer.WriteRawValue(title.GetRawText());
                }
                else
                {
                    Write(writer, property.Value, property.Value.ValueKind == JsonValueKind.Array ? property.Name : null);
                }
            }

            writer.WriteEndObject();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in value.EnumerateArray())
            {
                Write(writer, item, list);
            }

            writer.WriteEndArray();
        }
        else
        {
            writer.WriteRawValue(value.GetRawText());
        }
    }

    private static JsonElement? RunText(JsonElement run) =>
        HasProperties(run, 2) && Is(run, "type", "text") && run.TryGetProperty("text", out var text) ? text : null;

    private static JsonElement? CellText(JsonElement cell) =>
        HasProperties(cell, 1)
        && Only(cell, "content") is { } paragraph
        && HasProperties(paragraph, 2)
        && Is(paragraph, "type", "paragraph")
        && Only(paragraph, "inlines") is { } run
            ? RunText(run)
            : null;

    private static JsonElement? CaptionText(JsonElement caption) =>
        HasProperties(caption, 1) && Only(caption, "inlines") is { } run ? RunText(run) : null;

    private static bool HasProperties(JsonElement value, int count) =>
        value.ValueKind == JsonValueKind.Object && value.EnumerateObject().Count() == count;

    private static bool Is(JsonElement value, string name, string expected) =>
        value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String && property.ValueEquals(expected);

    // The item of an array that has exactly one.
    private static JsonElement? Only(JsonElement value, string name) =>
        value.TryGetProperty(name, out var array) && array.ValueKind == JsonValueKind.Array && array.GetArrayLength() == 1
            ? array[0]
            : null;
}
