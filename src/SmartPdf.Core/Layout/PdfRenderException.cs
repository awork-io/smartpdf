using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>
/// Thrown by convenience output methods (<see cref="RenderResult.Save"/> and <see cref="RenderResult.WriteTo"/>)
/// when rendering reported an error or produced no PDF.
/// </summary>
public sealed class PdfRenderException : InvalidOperationException
{
    /// <summary>Creates an exception describing why rendering did not succeed.</summary>
    /// <param name="diagnostics">Diagnostics reported during rendering.</param>
    public PdfRenderException(NodeList<Diagnostic> diagnostics)
        : base(FormatMessage(diagnostics))
    {
        Diagnostics = diagnostics ?? NodeList.Empty<Diagnostic>();
    }

    /// <summary>Diagnostics reported during rendering.</summary>
    public NodeList<Diagnostic> Diagnostics { get; }

    private static string FormatMessage(NodeList<Diagnostic>? diagnostics)
    {
        if (diagnostics is null || diagnostics.Count == 0)
        {
            return "Rendering did not produce a PDF.";
        }

        var errors = diagnostics
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .Select(static d => $"{d.Code} ({d.Path}): {d.Message}")
            .ToArray();

        return errors.Length == 0
            ? "Rendering did not produce a PDF."
            : "Rendering failed: " + string.Join("; ", errors);
    }
}
