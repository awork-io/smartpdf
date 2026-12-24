using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>The text properties of a node after theme defaults, inheritance and inline styles.</summary>
public sealed record ResolvedStyle
{
    /// <summary>The resource name of the font, or <see langword="null"/> for the default font.</summary>
    public string? FontFamily { get; init; }

    /// <summary>Whether text without a font family uses the bold default font.</summary>
    public FontWeight Weight { get; init; }

    /// <summary>Whether text without a font family uses the italic default font.</summary>
    public FontStyle FontStyle { get; init; }

    /// <summary>Whether a line is drawn under the text.</summary>
    public bool Underline { get; init; }

    /// <summary>Font size.</summary>
    public Length FontSize { get; init; } = Length.Pt(12);

    /// <summary>Text color.</summary>
    public Color Color { get; init; }

    /// <summary>Line height as a multiple of the font size.</summary>
    public double LineHeight { get; init; } = 1.2;

    /// <summary>Extra space after each character.</summary>
    public Length LetterSpacing { get; init; }

    /// <summary>Horizontal alignment.</summary>
    public TextAlign Align { get; init; }

    // Where the font family was set, for diagnostics.
    internal string? FontFamilyPath { get; init; }
}
