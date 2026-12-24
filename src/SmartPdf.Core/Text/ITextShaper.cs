using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Text;

/// <summary>
/// Turns text into positioned glyphs. Everything after shaping works on glyph runs.
/// </summary>
public interface ITextShaper
{
    /// <summary>Shapes one run of text in one font.</summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The font to shape with.</param>
    /// <param name="options">Run properties, or <c>null</c> for defaults.</param>
    GlyphRun Shape(string text, TrueTypeFont font, ShapingOptions? options = null);
}
