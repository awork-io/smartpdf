namespace SmartPdf.Core.Layout;

/// <summary>The part of one node on one page.</summary>
public sealed record LayoutBox
{
    /// <summary>JSON Pointer to the node.</summary>
    public required string NodePath { get; init; }

    /// <summary>The node's JSON type, such as <c>paragraph</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>Position and size without the margin.</summary>
    public required LayoutRect Bounds { get; init; }

    /// <summary>Why the box starts a new page.</summary>
    public BreakReason BreakReason { get; init; }

    /// <summary>Whether the content does not fit its area.</summary>
    public bool Overflow { get; init; }

    /// <summary>The painted lines, separated by line feeds; <see langword="null"/> for nodes without text.</summary>
    public string? Text { get; init; }

    /// <summary>The text style of a text node.</summary>
    public ResolvedStyle? Style { get; init; }

    /// <summary>The font of a text node.</summary>
    public ResolvedFont? Font { get; init; }
}
