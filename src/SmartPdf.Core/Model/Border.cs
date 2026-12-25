namespace SmartPdf.Core.Model;

/// <summary>
/// A solid border around a box.
/// </summary>
public sealed record Border
{
    /// <summary>Line width.</summary>
    public required Length Width { get; init; }

    /// <summary>Line color. Black by default.</summary>
    public Color Color { get; init; }

    /// <summary>Creates a border of one width and color on all sides.</summary>
    /// <param name="width">Line width.</param>
    /// <param name="color">Line color; black if not set.</param>
    public static Border All(Length width, Color? color = null) => new() { Width = width, Color = color ?? Color.Black };
}
