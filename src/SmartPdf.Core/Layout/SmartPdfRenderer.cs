using SmartPdf.Core.Conformance;
using SmartPdf.Core.Json;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Turns a document into a PDF.</summary>
public static class SmartPdfRenderer
{
    /// <summary>Lays out and writes a document. Problems with its data are reported as diagnostics.</summary>
    /// <param name="document">The document.</param>
    /// <param name="options">Host settings; the defaults have no default font and read no external resources.</param>
    /// <returns>The PDF, the diagnostics and the layout.</returns>
    /// <exception cref="ArgumentException">The <see cref="RenderOptions.Encryption"/> seed is shorter than 32 bytes.</exception>
    /// <exception cref="OperationCanceledException"><see cref="RenderOptions.CancellationToken"/> was cancelled.</exception>
    public static RenderResult Render(PdfDocument document, RenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        var diagnostics = new DiagnosticBag();
        diagnostics.AddRange(document.AttachedDiagnostics);
        options ??= new RenderOptions();
        options.CancellationToken.ThrowIfCancellationRequested();
        var fragments = Paginator.Layout(document, options, diagnostics);

        // Every document has a page, unless the page limit refused it.
        if (fragments.Pages.Count == 0)
        {
            return new RenderResult { Diagnostics = [.. diagnostics.Items] };
        }

        var emitter = PdfEmitter.Emit(document, fragments, options);
        diagnostics.AddRange(emitter.Problems);

        var profile = document.Conformance.Aggregate(ConformanceProfile.None, static (all, next) => all | next);
        emitter.Document.Encryption = options.Encryption;
        var result = ConformanceRenderer.Render(emitter.Document, profile);
        diagnostics.AddRange(result.Diagnostics.Select(emitter.ToDocumentPath));

        // Profiles report missing glyphs as errors; without one they would go unnoticed.
        if (profile == ConformanceProfile.None)
        {
            emitter.ReportMissingGlyphs(diagnostics);
        }

        return new RenderResult
        {
            Pdf = result.Pdf?.Bytes ?? default,
            Revision = result.Pdf,
            Diagnostics = [.. diagnostics.Items],
            Layout = LayoutReportBuilder.Build(fragments),
        };
    }

    /// <summary>Reads a JSON document and renders it. Invalid JSON is reported as a diagnostic.</summary>
    /// <param name="json">The JSON form of a document.</param>
    /// <param name="options">Host settings; the defaults have no default font and read no external resources.</param>
    /// <returns>The PDF, the diagnostics and the layout.</returns>
    /// <exception cref="ArgumentException">The <see cref="RenderOptions.Encryption"/> seed is shorter than 32 bytes.</exception>
    /// <exception cref="OperationCanceledException"><see cref="RenderOptions.CancellationToken"/> was cancelled.</exception>
    public static RenderResult RenderJson(string json, RenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        options?.CancellationToken.ThrowIfCancellationRequested();
        return SmartPdfJson.TryFromJson(json, out var document, out var diagnostic)
            ? Render(document, options)
            : new RenderResult { Diagnostics = [diagnostic] };
    }
}
