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

/// <summary>
/// Structured, machine-actionable diagnostic produced during preflight, layout, or rendering.
/// </summary>
public sealed record Diagnostic
{
    /// <summary>Stable diagnostic code (for example, <c>SPDF-UA-001</c>).</summary>
    public required string Code { get; init; }

    /// <summary>Severity of the diagnostic.</summary>
    public required DiagnosticSeverity Severity { get; init; }

    /// <summary>JSON Pointer path to the offending AST node (for example, <c>/sections/0/content/2</c>).</summary>
    public required string Path { get; init; }

    /// <summary>Concise human-readable description.</summary>
    public required string Message { get; init; }

    /// <summary>Actionable remediation hint for developers and AI agents.</summary>
    public string? FixHint { get; init; }

    /// <summary>Optional specification requirement ID (for example, <c>CNF-001/R5</c>).</summary>
    public string? RequirementId { get; init; }
}
