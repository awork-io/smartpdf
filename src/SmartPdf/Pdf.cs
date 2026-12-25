using SmartPdf.Core.Diagnostics;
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

    /// <summary>Appends the pages of several PDFs, with their links and bookmarks.</summary>
    /// <param name="pdfs">The files, in order.</param>
    /// <returns>The merged PDF and the diagnostics.</returns>
    public static OperationResult Merge(params IReadOnlyList<ReadOnlyMemory<byte>> pdfs) => PdfOperations.Merge(pdfs);

    /// <summary>Splits a PDF into one PDF per page.</summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The pages and the diagnostics.</returns>
    public static SplitResult Split(ReadOnlyMemory<byte> pdf) => PdfOperations.Split(pdf);

    /// <summary>Extracts, reorders or repeats pages.</summary>
    /// <param name="pdf">The file.</param>
    /// <param name="pageNumbers">The 1-based numbers of the pages, in the order wanted.</param>
    /// <returns>The new PDF and the diagnostics.</returns>
    public static OperationResult ExtractPages(ReadOnlyMemory<byte> pdf, params IReadOnlyList<int> pageNumbers) =>
        PdfOperations.ExtractPages(pdf, pageNumbers);

    /// <summary>Stamps the same overlay, such as a watermark or a footer, on the pages of a PDF.</summary>
    /// <param name="pdf">The file.</param>
    /// <param name="overlay">A block laid out on the visible area of each page, without margins.</param>
    /// <param name="options">Layer, pages and resources; by default every page is stamped on top.</param>
    /// <param name="renderOptions">Host settings, as for <see cref="Render"/>.</param>
    /// <returns>The stamped PDF and the diagnostics.</returns>
    public static OperationResult Stamp(
        ReadOnlyMemory<byte> pdf,
        BlockNode overlay,
        StampOptions? options = null,
        RenderOptions? renderOptions = null) => PdfOperations.Stamp(pdf, overlay, options, WithDefaults(renderOptions));

    /// <summary>Stamps an overlay that differs from page to page.</summary>
    /// <param name="pdf">The file.</param>
    /// <param name="overlayFactory">
    /// Gives the overlay for a 1-based page number and the page count, or <c>null</c> to leave the page alone.
    /// </param>
    /// <param name="options">Layer, pages and resources; by default every page is stamped on top.</param>
    /// <param name="renderOptions">Host settings, as for <see cref="Render"/>.</param>
    /// <returns>The stamped PDF and the diagnostics.</returns>
    public static OperationResult Stamp(
        ReadOnlyMemory<byte> pdf,
        Func<int, int, BlockNode?> overlayFactory,
        StampOptions? options = null,
        RenderOptions? renderOptions = null) => PdfOperations.Stamp(pdf, overlayFactory, options, WithDefaults(renderOptions));

    /// <summary>Makes an existing PDF a PDF/A-3b Factur-X invoice by attaching the invoice XML.</summary>
    /// <param name="existingPdf">The invoice PDF. It is not changed.</param>
    /// <param name="invoiceXml">The Cross Industry Invoice XML. It is embedded as it is and not checked.</param>
    /// <param name="level">The profile the XML follows.</param>
    /// <param name="options">Attachment name, metadata values and checks.</param>
    /// <returns>The hybrid invoice and the diagnostics.</returns>
    public static OperationResult AttachFacturX(
        ReadOnlyMemory<byte> existingPdf,
        ReadOnlyMemory<byte> invoiceXml,
        FacturXConformanceLevel level = FacturXConformanceLevel.EN16931,
        AttachFacturXOptions? options = null) => PdfOperations.AttachFacturX(existingPdf, invoiceXml, level, options);

    /// <summary>Reads the invoice XML of a Factur-X (ZUGFeRD 2.1 or later) PDF.</summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The profile, the file name and the XML.</returns>
    public static FacturXReadResult ReadFacturX(ReadOnlyMemory<byte> pdf) => PdfOperations.ReadFacturX(pdf);

    /// <summary>Looks for the usual reasons why an existing PDF is not PDF/A-3b.</summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The errors found; empty if there are none.</returns>
    public static NodeList<Diagnostic> CheckPdfA3b(ReadOnlyMemory<byte> pdf) => PdfOperations.CheckPdfA3b(pdf);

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
