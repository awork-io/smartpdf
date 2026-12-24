using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A clickable link to a web page, mail address or phone number.
/// </summary>
public sealed record Link : InlineNode
{
    /// <summary>
    /// Creates a link with inline content.
    /// </summary>
    /// <param name="inlines">The visible content.</param>
    [JsonConstructor]
    public Link(NodeList<InlineNode> inlines) => Inlines = inlines;

    /// <summary>
    /// Creates a link with plain text.
    /// </summary>
    /// <param name="text">The visible text.</param>
    public Link(string text)
        : this([new TextRun(text)])
    {
    }

    /// <summary>The visible content. A link without text shows its target.</summary>
    public NodeList<InlineNode> Inlines { get; init; }

    /// <summary>The target: an <c>http</c>, <c>https</c>, <c>mailto</c> or <c>tel</c> URI.</summary>
    public required string Uri { get; init; }

    /// <summary>Description for screen readers; the visible text if not set.</summary>
    public string? Alt { get; init; }

    /// <summary>Name of a style in <see cref="Theme.Styles"/>. It wins over the theme and inherited styles.</summary>
    public string? StyleName { get; init; }
}
