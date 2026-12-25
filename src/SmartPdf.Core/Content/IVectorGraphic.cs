using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Content;

/// <summary>A vector picture that is written into the PDF as a form XObject.</summary>
public interface IVectorGraphic
{
    /// <summary>Gets the natural width in points, above zero.</summary>
    double Width { get; }

    /// <summary>Gets the natural height in points, above zero.</summary>
    double Height { get; }

    /// <summary>
    /// Writes the picture as a form XObject that covers (0, 0) to (<see cref="Width"/>, <see cref="Height"/>) in PDF
    /// coordinates. The form is not tagged: the page that paints it tags it or marks it as an artifact.
    /// </summary>
    /// <param name="writer">The writer of the PDF file.</param>
    /// <param name="reference">The reserved reference of the form. Other objects the form needs get their own.</param>
    void WriteFormXObject(CosWriter writer, CosIndirectReference reference);
}
