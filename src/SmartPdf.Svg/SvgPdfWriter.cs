using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Model;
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
    /// <summary>
    /// Writes the graphic as a new Form XObject. It has no font, so <c>text</c> is not painted; use the overload with
    /// <see cref="SvgWriteOptions"/> for that.
    /// </summary>
    /// <param name="writer">The writer of the PDF file.</param>
    /// <param name="graphic">The graphic.</param>
    /// <returns>The reference to use in the <c>/XObject</c> resources.</returns>
    public static CosIndirectReference Write(CosWriter writer, SvgGraphic graphic) => Write(writer, graphic, options: null, out _);

    /// <summary>Writes the graphic as a new Form XObject, with the fonts for its text.</summary>
    /// <param name="writer">The writer of the PDF file.</param>
    /// <param name="graphic">The graphic.</param>
    /// <param name="options">The fonts; they are embedded with this form.</param>
    /// <param name="diagnostics">What could not be painted, such as text without a font.</param>
    /// <returns>The reference to use in the <c>/XObject</c> resources.</returns>
    public static CosIndirectReference Write(
        CosWriter writer, SvgGraphic graphic, SvgWriteOptions? options, out NodeList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(writer);
        var reference = writer.Reserve();
        Write(writer, reference, graphic, options, out diagnostics);
        return reference;
    }

    /// <summary>
    /// Writes the graphic as a Form XObject with an object number chosen by the caller. It has no font, so
    /// <c>text</c> is not painted.
    /// </summary>
    /// <param name="writer">The writer of the PDF file.</param>
    /// <param name="reference">A reserved reference, or an object to replace in an incremental update.</param>
    /// <param name="graphic">The graphic.</param>
    public static void Write(CosWriter writer, CosIndirectReference reference, SvgGraphic graphic) =>
        Write(writer, reference, graphic, options: null, out _);

    /// <summary>Writes the graphic as a Form XObject with an object number chosen by the caller.</summary>
    /// <param name="writer">The writer of the PDF file.</param>
    /// <param name="reference">A reserved reference, or an object to replace in an incremental update.</param>
    /// <param name="graphic">The graphic.</param>
    /// <param name="options">The fonts; they are embedded with this form.</param>
    /// <param name="diagnostics">What could not be painted, such as text without a font.</param>
    public static void Write(
        CosWriter writer,
        CosIndirectReference reference,
        SvgGraphic graphic,
        SvgWriteOptions? options,
        out NodeList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(graphic);

        var text = SvgTextLayout.Create(graphic.Commands, options ?? new SvgWriteOptions());
        diagnostics = text.Diagnostics;
        WriteStandalone(writer, reference, graphic, text);
    }

    // The fonts of the text are embedded together with the form.
    internal static void WriteStandalone(CosWriter writer, CosIndirectReference reference, SvgGraphic graphic, SvgTextLayout text)
    {
        var fonts = new SvgFontTable(writer);
        WriteForm(writer, reference, graphic, text, fonts.Get);
        fonts.Write();
    }

    internal static void WriteForm(
        CosWriter writer,
        CosIndirectReference reference,
        SvgGraphic graphic,
        SvgTextLayout text,
        Func<TrueTypeFont, (CosName Name, CosIndirectReference Reference, EmbeddedFont Font)> fonts)
    {
        var form = SvgFormContent.Build(new SvgWriteContext(writer, text, fonts, graphic.Width, graphic.Height), graphic.Commands);

        // SVG has y pointing down and counts in CSS pixels; PDF has y pointing up and counts in points.
        var scale = graphic.Width > 0 ? graphic.WidthInPoints / graphic.Width : 1;
        form.Dictionary["Matrix"] = new CosArray
        {
            new CosReal(scale), new CosInteger(0), new CosInteger(0), new CosReal(-scale), new CosInteger(0), new CosReal(graphic.HeightInPoints),
        };
        writer.WriteObject(reference, form);
    }
}
