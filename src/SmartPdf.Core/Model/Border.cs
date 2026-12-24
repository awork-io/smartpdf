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
}
