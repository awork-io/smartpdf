namespace SmartPdf.Core.Text;

/// <summary>
/// Run properties a shaper may use.
/// </summary>
public sealed record ShapingOptions
{
    /// <summary>Gets the ISO 15924 script tag, such as <c>Latn</c>; <c>null</c> lets the shaper decide.</summary>
    public string? Script { get; init; }

    /// <summary>
    /// Gets the direction of the text, which is then shaped as one run; <c>null</c> lets the shaper apply the
    /// Unicode Bidirectional Algorithm.
    /// </summary>
    public TextDirection? Direction { get; init; }

    /// <summary>Gets OpenType feature settings, such as <c>liga</c>.</summary>
    public IReadOnlyList<string> Features { get; init; } = [];
}
