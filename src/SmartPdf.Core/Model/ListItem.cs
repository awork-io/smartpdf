using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// An item of a <see cref="List"/>.
/// </summary>
/// <param name="Content">The blocks of the item.</param>
[method: JsonConstructor]
public sealed record ListItem(NodeList<BlockNode> Content)
{
    /// <summary>
    /// Creates an item with one paragraph of plain text.
    /// </summary>
    /// <param name="text">The text.</param>
    public ListItem(string text)
        : this([new Paragraph(text)])
    {
    }

    /// <summary>
    /// Converts a string to an item with one paragraph.
    /// </summary>
    /// <param name="text">The text.</param>
    public static implicit operator ListItem(string text) => new(text);
}
