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

    /// <summary>
    /// How many lines at least stay at the bottom of a page when the paragraph is split; 2 if not set.
    /// </summary>
    public int? Orphans { get; init; }

    /// <summary>
    /// How many lines at least go to the next page when the paragraph is split; 2 if not set.
    /// </summary>
    public int? Widows { get; init; }

    /// <summary>
    /// The most lines the paragraph has. Text that wraps to more is cut, and the last line ends with an ellipsis;
    /// unlimited if not set.
    /// </summary>
    public int? MaxLines { get; init; }

    /// <summary>Text style overrides.</summary>
    public TextStyle? Style { get; init; }

    /// <summary>Name of a style in <see cref="Theme.Styles"/>. It wins over the theme and inherited styles.</summary>
    public string? StyleName { get; init; }

    /// <summary>
    /// Converts a string to a paragraph of plain text.
    /// </summary>
    /// <param name="text">The text.</param>
    public static implicit operator Paragraph(string text) => new(text);
}
