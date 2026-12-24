namespace SmartPdf.Core.Model;

/// <summary>
/// The width of one table column: fixed, sized to its content, or a share of what is left.
/// </summary>
public readonly record struct TableTrack
{
    /// <summary>How the width is found.</summary>
    public TableTrackKind Kind { get; init; }

    /// <summary>Points for a fixed column, the weight for a shared one.</summary>
    public double Value { get; init; }

    /// <summary>Horizontal alignment of the text in this column.</summary>
    public TextAlign? Align { get; init; }

    /// <summary>Gets a column as wide as its content.</summary>
    public static TableTrack Auto => default;

    /// <summary>
    /// Creates a column that shares the free width.
    /// </summary>
    /// <param name="weight">Its share compared to the other shared columns.</param>
    public static TableTrack Fr(double weight = 1) => new() { Kind = TableTrackKind.Fraction, Value = weight };

    /// <summary>
    /// Creates a column of a fixed width.
    /// </summary>
    /// <param name="points">The width in points.</param>
    public static TableTrack Pt(double points) => new() { Kind = TableTrackKind.Fixed, Value = points };

    /// <summary>
    /// Creates a column of a fixed width.
    /// </summary>
    /// <param name="width">The width.</param>
    public static TableTrack Fixed(Length width) => Pt(width.Points);
}
