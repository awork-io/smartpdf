using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using SmartPdf.Svg.Writing;

namespace SmartPdf.Svg;

/// <summary>An <see cref="SvgGraphic"/> as the layout engine places it, with its size in points.</summary>
internal sealed class SvgVectorGraphic(SvgGraphic graphic, SvgTextLayout text) : ITextVectorGraphic
{
    public double Width => graphic.WidthInPoints;

    public double Height => graphic.HeightInPoints;

    public IReadOnlyList<GlyphRun> Runs { get; } = text.Runs;

    public void WriteFormXObject(CosWriter writer, CosIndirectReference reference) =>
        SvgPdfWriter.WriteStandalone(writer, reference, graphic, text);

    public void WriteFormXObject(
        CosWriter writer,
        CosIndirectReference reference,
        Func<TrueTypeFont, (CosName Name, CosIndirectReference Reference, EmbeddedFont Font)> fonts) =>
        SvgPdfWriter.WriteForm(writer, reference, graphic, text, fonts);
}
