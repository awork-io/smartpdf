using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Fonts;
using SmartPdf.Svg;

namespace SmartPdf;

/// <summary>
/// Turns documents into PDFs with no setup: text that names no font family is painted in Noto Sans, and images may be
/// JPEG, PNG or SVG.
/// </summary>
public static class Pdf
{
    /// <summary>Lays out and writes a document. Problems with its data are reported as diagnostics.</summary>
    /// <param name="document">The document.</param>
    /// <param name="options">
    /// Host settings, such as a resource resolver. A <see cref="RenderOptions.DefaultFont"/> set here replaces Noto Sans.
    /// </param>
    /// <returns>The PDF, the diagnostics and the layout.</returns>
    public static RenderResult Render(PdfDocument document, RenderOptions? options = null) =>
        SmartPdfRenderer.Render(document, WithDefaults(options));

    /// <summary>Reads a JSON document and renders it. Invalid JSON is reported as a diagnostic.</summary>
    /// <param name="json">The JSON form of a document.</param>
    /// <param name="options">
    /// Host settings, such as a resource resolver. A <see cref="RenderOptions.DefaultFont"/> set here replaces Noto Sans.
    /// </param>
    /// <returns>The PDF, the diagnostics and the layout.</returns>
    public static RenderResult RenderJson(string json, RenderOptions? options = null) =>
        SmartPdfRenderer.RenderJson(json, WithDefaults(options));

    // A host font comes without Noto Bold, so that two type families are never mixed by accident.
    private static RenderOptions WithDefaults(RenderOptions? options)
    {
        var result = options ?? DefaultFonts.CreateRenderOptions();
        if (result.DefaultFont is null)
        {
            result = result with
            {
                DefaultFont = DefaultFonts.Regular,
                DefaultBoldFont = result.DefaultBoldFont ?? DefaultFonts.Bold,
                DefaultItalicFont = result.DefaultItalicFont ?? DefaultFonts.Italic,
            };
        }

        return result.VectorDecoder is null ? result.WithSvg() : result;
    }
}
