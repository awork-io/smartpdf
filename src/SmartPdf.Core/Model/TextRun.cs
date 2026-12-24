namespace SmartPdf.Core.Model;

/// <summary>
/// A run of text.
/// </summary>
/// <param name="Text">The text.</param>
public sealed record TextRun(string Text) : InlineNode
{
    /// <summary>Text style overrides.</summary>
    public TextStyle? Style { get; init; }

    /// <summary>Name of a style in <see cref="Theme.Styles"/>. It wins over the theme and inherited styles.</summary>
    public string? StyleName { get; init; }

    /// <summary>
    /// Converts a string to a text run.
    /// </summary>
    /// <param name="text">The text.</param>
    public static implicit operator TextRun(string text) => new(text);
}
