namespace SmartPdf.Core.Diagnostics;

/// <summary>
/// Severity level of a SmartPdf diagnostic.
/// </summary>
public enum DiagnosticSeverity
{
    /// <summary>Informational note.</summary>
    Info,

    /// <summary>Non-fatal issue that may degrade output or compliance.</summary>
    Warning,

    /// <summary>Fatal issue that violates document or conformance requirements.</summary>
    Error,
}
