using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>
/// Lets paragraphs, headings, list items and cells take <c>"text"</c> in place of their content. The property only
/// exists in JSON and is only read.
/// </summary>
internal static class ShorthandText
{
    internal const string Name = "text";

    /// <summary>The property that <c>"text"</c> stands for, or <see langword="null"/> if the type takes no text.</summary>
    internal static string? ContentOf(Type type)
    {
        if (type == typeof(Paragraph) || type == typeof(Heading))
        {
            return "inlines";
        }

        return type == typeof(ListItem) || type == typeof(TableCell) ? "content" : null;
    }

    /// <summary>A contract modifier for the serializer.</summary>
    internal static void Accept(JsonTypeInfo type)
    {
        if (ContentOf(type.Type) is not { } content)
        {
            return;
        }

        // Either property may be given, so neither is required on its own.
        type.Properties.Single(p => p.Name == content).IsRequired = false;
        // The source generator's factory; CreateJsonPropertyInfo(Type, string) would need reflection.
        type.Properties.Add(JsonMetadataServices.CreatePropertyInfo(
            type.Options,
            new JsonPropertyInfoValues<string>
            {
                IsProperty = true,
                IsPublic = true,
                DeclaringType = type.Type,
                PropertyName = Name,
                JsonPropertyName = Name,
                Setter = (node, value) => SetText(node, value, content),
            }));
        type.OnDeserialized = node =>
        {
            if (!HasContent(node))
            {
                throw new JsonException($"\"{content}\" or \"{Name}\" is required.");
            }
        };
    }

    // C# forbids null content, but it is what the constructor gets when the property is absent.
    private static bool HasContent(object node) => node switch
    {
        Paragraph paragraph => paragraph.Inlines is not null,
        Heading heading => heading.Inlines is not null,
        ListItem item => item.Content is not null,
        TableCell cell => cell.Content is not null,
        _ => true,
    };

    private static void SetText(object node, string? text, string content)
    {
        if (text is null)
        {
            throw new JsonException($"\"{Name}\" must be a string.");
        }

        if (HasContent(node))
        {
            throw new JsonException($"Use either \"{Name}\" or \"{content}\", not both.");
        }

        switch (node)
        {
            case Paragraph paragraph:
                SetInlines(paragraph, [new TextRun(text)]);
                break;
            case Heading heading:
                SetInlines(heading, [new TextRun(text)]);
                break;
            case ListItem item:
                SetContent(item, [new Paragraph(text)]);
                break;
            case TableCell cell:
                SetContent(cell, [new Paragraph(text)]);
                break;
        }
    }

    // The records are immutable, and the serializer creates them before it reads "text".
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Inlines")]
    private static extern void SetInlines(Paragraph node, NodeList<InlineNode> value);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Inlines")]
    private static extern void SetInlines(Heading node, NodeList<InlineNode> value);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Content")]
    private static extern void SetContent(ListItem node, NodeList<BlockNode> value);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Content")]
    private static extern void SetContent(TableCell node, NodeList<BlockNode> value);
}
