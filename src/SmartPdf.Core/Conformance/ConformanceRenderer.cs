using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;

namespace SmartPdf.Core.Conformance;

/// <summary>
/// Runs preflight and writes the document with the identification its profiles require.
/// </summary>
internal static class ConformanceRenderer
{
    /// <summary>Renders a document.</summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The standards to meet.</param>
    /// <param name="preflight">
    /// <c>false</c> writes the file without checks. Only for tests that prove validators reject it.
    /// </param>
    internal static ConformanceResult Render(DocumentBuilder document, ConformanceProfile profile, bool preflight = true)
    {
        var diagnostics = preflight ? Preflight.Check(document, profile) : [];
        if (diagnostics.Any(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
        {
            return new ConformanceResult(Pdf: null, diagnostics);
        }

        var settings = new DocumentSettings(profile.HasFlag(ConformanceProfile.PdfA2b), profile.HasFlag(ConformanceProfile.PdfUA1))
        {
            PdfA3b = profile.HasFlag(ConformanceProfile.PdfA3b),
            PdfA4 = profile.HasFlag(ConformanceProfile.PdfA4),
            PdfUA2 = profile.HasFlag(ConformanceProfile.PdfUA2),
        };
        return new ConformanceResult(document.Write(settings), diagnostics);
    }
}
