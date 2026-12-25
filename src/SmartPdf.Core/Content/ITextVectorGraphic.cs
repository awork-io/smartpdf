using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Content;

/// <summary>
/// A vector picture with real text. Its glyphs go into the fonts of the document, so that each font is embedded once,
/// and preflight checks its text like that of the pages.
/// </summary>
internal interface ITextVectorGraphic : IVectorGraphic
{
    /// <summary>Gets the text the picture shows.</summary>
    IReadOnlyList<GlyphRun> Runs { get; }

    /// <summary>
    /// Writes the form like <see cref="IVectorGraphic.WriteFormXObject"/>, with the fonts of the document.
    /// </summary>
    /// <param name="writer">The writer of the PDF file.</param>
    /// <param name="reference">The reserved reference of the form.</param>
    /// <param name="fonts">Gives the resource of a font and the record of the glyphs used from it.</param>
    void WriteFormXObject(
        CosWriter writer,
        CosIndirectReference reference,
        Func<TrueTypeFont, (CosName Name, CosIndirectReference Reference, EmbeddedFont Font)> fonts);
}
