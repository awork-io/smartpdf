using SmartPdf.Core.Cos;
using SmartPdf.Svg.Writing;

namespace SmartPdf.Svg;

/// <summary>
/// Writes an <see cref="SvgGraphic"/> as a vector PDF Form XObject.
/// </summary>
/// <remarks>
/// The form's natural size is <see cref="SvgGraphic.WidthInPoints"/> × <see cref="SvgGraphic.HeightInPoints"/>, with
/// its lower left corner at the origin. To place it, save the graphics state, set <c>cm</c> and paint it with
/// <c>Do</c>. The form is not tagged: put the <c>Do</c> into a <c>/Figure</c> with alternative text, or into an
/// artifact.
/// </remarks>
public static class SvgPdfWriter
{
    /// <summary>Writes the graphic as a new Form XObject.</summary>
    /// <param name="writer">The writer of the PDF file.</param>
    /// <param name="graphic">The graphic.</param>
    /// <returns>The reference to use in the <c>/XObject</c> resources.</returns>
    public static CosIndirectReference Write(CosWriter writer, SvgGraphic graphic)
    {
        ArgumentNullException.ThrowIfNull(writer);
        var reference = writer.Reserve();
        Write(writer, reference, graphic);
        return reference;
    }

    /// <summary>Writes the graphic as a Form XObject with an object number chosen by the caller.</summary>
    /// <param name="writer">The writer of the PDF file.</param>
    /// <param name="reference">A reserved reference, or an object to replace in an incremental update.</param>
    /// <param name="graphic">The graphic.</param>
    public static void Write(CosWriter writer, CosIndirectReference reference, SvgGraphic graphic)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(graphic);

        var form = SvgFormContent.Build(writer, graphic.Commands, graphic.Width, graphic.Height);

        // SVG has y pointing down and counts in CSS pixels; PDF has y pointing up and counts in points.
        var scale = graphic.Width > 0 ? graphic.WidthInPoints / graphic.Width : 1;
        form.Dictionary["Matrix"] = new CosArray
        {
            new CosReal(scale), new CosInteger(0), new CosInteger(0), new CosReal(-scale), new CosInteger(0), new CosReal(graphic.HeightInPoints),
        };
        writer.WriteObject(reference, form);
    }
}
