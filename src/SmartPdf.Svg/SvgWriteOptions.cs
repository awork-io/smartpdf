using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;

namespace SmartPdf.Svg;

/// <summary>
/// The fonts for <c>text</c> elements. Documents do not need this: there the fonts of the render options are used.
/// </summary>
public sealed record SvgWriteOptions
{
    /// <summary>Gets the font for text. Without it, text is not painted.</summary>
    public TrueTypeFont? Font { get; init; }

    /// <summary>Gets the font for bold text; <see cref="Font"/> if not set.</summary>
    public TrueTypeFont? BoldFont { get; init; }

    /// <summary>Gets the font for italic text; <see cref="Font"/> if not set. Bold italic text uses the bold font.</summary>
    public TrueTypeFont? ItalicFont { get; init; }

    /// <summary>Gets what turns text into glyphs. Defaults to <see cref="OpenTypeTextShaper"/>.</summary>
    public ITextShaper TextShaper { get; init; } = new OpenTypeTextShaper();
}
