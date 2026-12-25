using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;

namespace SmartPdf.Svg;

/// <summary>An <see cref="SvgGraphic"/> as the layout engine places it, with its size in points.</summary>
internal sealed class SvgVectorGraphic(SvgGraphic graphic) : IVectorGraphic
{
    public double Width => graphic.WidthInPoints;

    public double Height => graphic.HeightInPoints;

    public void WriteFormXObject(CosWriter writer, CosIndirectReference reference) => SvgPdfWriter.Write(writer, reference, graphic);
}
