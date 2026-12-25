using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;

namespace SmartPdf.Svg.Writing;

/// <summary>What all forms of one graphic share.</summary>
/// <param name="Writer">The writer of the PDF file.</param>
/// <param name="Text">The placed text.</param>
/// <param name="Fonts">Gives the resource of a font and the record of the glyphs used from it.</param>
/// <param name="Width">The width of the viewport.</param>
/// <param name="Height">The height of the viewport.</param>
internal sealed record SvgWriteContext(
    CosWriter Writer,
    SvgTextLayout Text,
    Func<TrueTypeFont, (CosName Name, CosIndirectReference Reference, EmbeddedFont Font)> Fonts,
    double Width,
    double Height)
{
    /// <summary>Gets the shadings, so that equal functions are written once.</summary>
    internal SvgShadings Shadings { get; } = new(Writer);
}
