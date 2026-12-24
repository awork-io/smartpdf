namespace SmartPdf.Core.Model;

/// <summary>
/// Text properties. They inherit down the tree; <see langword="null"/> means inherit.
/// </summary>
public sealed record TextStyle
{
    /// <summary>Logical name of a font in <see cref="PdfDocument.Resources"/>.</summary>
    public string? FontFamily { get; init; }

    /// <summary>
    /// Normal or bold default font. It only applies to text without a <see cref="FontFamily"/>: a named font is
    /// used as it is, and bold text is never synthesized.
    /// </summary>
    public FontWeight? Weight { get; init; }

    /// <summary>
    /// Upright or italic default font. Like <see cref="Weight"/> it only applies to text without a
    /// <see cref="FontFamily"/>, and italic text is never synthesized.
    /// </summary>
    public FontStyle? FontStyle { get; init; }

    /// <summary>Whether a line is drawn under the text.</summary>
    public bool? Underline { get; init; }

    /// <summary>Font size.</summary>
    public Length? FontSize { get; init; }

    /// <summary>Text color.</summary>
    public Color? Color { get; init; }

    /// <summary>Line height as a multiple of the font size.</summary>
    public double? LineHeight { get; init; }

    /// <summary>Extra space between characters.</summary>
    public Length? LetterSpacing { get; init; }

    /// <summary>Horizontal alignment.</summary>
    public TextAlign? Align { get; init; }
}
