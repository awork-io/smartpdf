using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// Emphasized text.
/// </summary>
/// <param name="Inlines">The inline content.</param>
[method: JsonConstructor]
public sealed record Emphasis(NodeList<InlineNode> Inlines) : InlineNode
{
    /// <summary>
    /// Creates a node with plain text.
    /// </summary>
    /// <param name="text">The text.</param>
    public Emphasis(string text)
        : this([new TextRun(text)])
    {
    }
}
