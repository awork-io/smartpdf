using System.Text;
using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Text;

/// <summary>
/// Maps each Unicode scalar to one glyph through <c>cmap</c> and <c>hmtx</c>, in logical order.
/// It applies no kerning, ligatures or bidirectional reordering and ignores <see cref="ShapingOptions"/>.
/// </summary>
public sealed class BasicTextShaper : ITextShaper
{
    /// <inheritdoc/>
    public GlyphRun Shape(string text, TrueTypeFont font, ShapingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(font);

        var glyphs = new List<ShapedGlyph>(text.Length);
        for (var index = 0; index < text.Length;)
        {
            // An unpaired surrogate decodes as U+FFFD and consumes one code unit.
            Rune.DecodeFromUtf16(text.AsSpan(index), out var rune, out var length);
            var glyph = font.GetGlyphId(rune.Value);
            glyphs.Add(new ShapedGlyph(glyph, font.GetAdvanceWidth(glyph), 0, 0, index));
            index += length;
        }

        return new GlyphRun(text, font, glyphs);
    }
}
