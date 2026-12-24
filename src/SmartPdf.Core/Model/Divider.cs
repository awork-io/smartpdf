namespace SmartPdf.Core.Model;

/// <summary>
/// A horizontal rule.
/// </summary>
public sealed record Divider : BlockNode
{
    /// <summary>Line color.</summary>
    public Color? Color { get; init; }

    /// <summary>Line thickness.</summary>
    public Length? Thickness { get; init; }
}
