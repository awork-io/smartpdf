namespace SmartPdf.Core.Model;

/// <summary>
/// Lengths for the four sides of a box, used for margins and padding. Unset sides are zero.
/// </summary>
public sealed record Edges
{
    /// <summary>Top side.</summary>
    public Length Top { get; init; }

    /// <summary>Right side.</summary>
    public Length Right { get; init; }

    /// <summary>Bottom side.</summary>
    public Length Bottom { get; init; }

    /// <summary>Left side.</summary>
    public Length Left { get; init; }

    /// <summary>
    /// Creates edges with the same length on every side.
    /// </summary>
    /// <param name="length">The length of each side.</param>
    public static Edges All(Length length) => new() { Top = length, Right = length, Bottom = length, Left = length };

    /// <summary>
    /// Creates edges with one length for top and bottom and one for left and right.
    /// </summary>
    /// <param name="vertical">Top and bottom.</param>
    /// <param name="horizontal">Left and right.</param>
    public static Edges Symmetric(Length vertical, Length horizontal) =>
        new() { Top = vertical, Right = horizontal, Bottom = vertical, Left = horizontal };
}
