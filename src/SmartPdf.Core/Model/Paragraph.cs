using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A paragraph of text.
/// </summary>
/// <param name="Inlines">The inline content.</param>
[method: JsonConstructor]
public sealed record Paragraph(NodeList<InlineNode> Inlines) : BlockNode
{
    /// <summary>
    /// Creates a node with plain text.
    /// </summary>
    /// <param name="text">The text.</param>
    public Paragraph(string text)
        : this([new TextRun(text)])
    {
    }

    /// <summary>Text style overrides.</summary>
    public TextStyle? Style { get; init; }

    /// <summary>Name of a style in <see cref="Theme.Styles"/>. It wins over the theme and inherited styles.</summary>
    public string? StyleName { get; init; }
}
