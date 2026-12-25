using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Barcodes;

/// <summary>Creates the diagnostics of this package.</summary>
internal static class BarcodeDiagnostics
{
    internal static Diagnostic Error(string code, string path, string message, string fixHint, string requirementId) => new()
    {
        Code = code,
        Severity = DiagnosticSeverity.Error,
        Path = path,
        Message = message,
        FixHint = fixHint,
        RequirementId = requirementId,
    };
}
