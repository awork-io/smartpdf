using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// Text of strong importance.
/// </summary>
/// <param name="Inlines">The inline content.</param>
[method: JsonConstructor]
public sealed record Strong(NodeList<InlineNode> Inlines) : InlineNode
{
    /// <summary>
    /// Creates a node with plain text.
    /// </summary>
    /// <param name="text">The text.</param>
    public Strong(string text)
        : this([new TextRun(text)])
    {
    }
}
