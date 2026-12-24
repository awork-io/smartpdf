using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;

namespace SmartPdf;

/// <summary>
/// Convenience extension methods on <see cref="PdfDocument"/> using the bundled default fonts.
/// </summary>
public static class PdfDocumentExtensions
{
    /// <summary>Renders <paramref name="document"/> with the bundled default fonts. Never throws on content errors.</summary>
    /// <param name="document">The document to render.</param>
    /// <param name="options">Optional host settings.</param>
    /// <returns>The PDF bytes, diagnostics, and layout report.</returns>
    public static RenderResult Render(this PdfDocument document, RenderOptions? options = null) =>
        Pdf.Render(document, options);

    /// <summary>Renders <paramref name="document"/> and writes the PDF bytes to <paramref name="destination"/>.</summary>
    /// <param name="document">The document to render.</param>
    /// <param name="destination">The writable stream to receive the PDF bytes.</param>
    /// <param name="options">Optional host settings.</param>
    /// <exception cref="PdfRenderException">Rendering reported an error, such as a missing image.</exception>
    public static void WriteTo(this PdfDocument document, Stream destination, RenderOptions? options = null) =>
        Pdf.Render(document, options).WriteTo(destination);

    /// <summary>Renders <paramref name="document"/> and saves the PDF directly to <paramref name="path"/>.</summary>
    /// <param name="document">The document to render.</param>
    /// <param name="path">The file path to create or overwrite.</param>
    /// <param name="options">Optional host settings.</param>
    /// <exception cref="PdfRenderException">Rendering reported an error, such as a missing image.</exception>
    public static void Save(this PdfDocument document, string path, RenderOptions? options = null) =>
        Pdf.Render(document, options).Save(path);
}
