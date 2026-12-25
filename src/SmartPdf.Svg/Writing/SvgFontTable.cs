using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;

namespace SmartPdf.Svg.Writing;

/// <summary>The fonts of one graphic that is written on its own, without a document that has fonts already.</summary>
/// <param name="writer">The writer of the PDF file.</param>
internal sealed class SvgFontTable(CosWriter writer)
{
    private readonly Dictionary<TrueTypeFont, (CosName Name, CosIndirectReference Reference, EmbeddedFont Font)> _fonts = [];

    internal (CosName Name, CosIndirectReference Reference, EmbeddedFont Font) Get(TrueTypeFont font)
    {
        if (!_fonts.TryGetValue(font, out var entry))
        {
            entry = (new CosName($"F{_fonts.Count + 1}"), writer.Reserve(), new EmbeddedFont(font));
            _fonts.Add(font, entry);
        }

        return entry;
    }

    /// <summary>Writes the fonts. Call once, after all text has been added.</summary>
    internal void Write()
    {
        foreach (var (_, reference, embedded) in _fonts.Values)
        {
            embedded.WriteTo(writer, reference);
        }
    }
}
