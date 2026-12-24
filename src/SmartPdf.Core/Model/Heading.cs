using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A section heading.
/// </summary>
public sealed record Heading : BlockNode
{
    /// <summary>
    /// Creates a heading with inline content.
    /// </summary>
    /// <param name="level">Outline level from 1 (top) to 6.</param>
    /// <param name="inlines">The heading content.</param>
    [JsonConstructor]
    public Heading(int level, NodeList<InlineNode> inlines)
    {
        Level = level;
        Inlines = inlines;
    }

    /// <summary>
    /// Creates a heading with plain text.
    /// </summary>
    /// <param name="level">Outline level from 1 (top) to 6.</param>
    /// <param name="text">The heading text.</param>
    public Heading(int level, string text)
        : this(level, [new TextRun(text)])
    {
    }

    /// <summary>Outline level from 1 (top) to 6.</summary>
    public int Level { get; init; }

    /// <summary>The heading content.</summary>
    public NodeList<InlineNode> Inlines { get; init; }

    /// <summary>Text style overrides.</summary>
    public TextStyle? Style { get; init; }

    /// <summary>Name of a style in <see cref="Theme.Styles"/>. It wins over the theme and inherited styles.</summary>
    public string? StyleName { get; init; }
}
