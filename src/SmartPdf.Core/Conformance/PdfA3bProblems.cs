using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Conformance;

/// <summary>The diagnostics of <see cref="PdfA3bInspection"/>.</summary>
internal static class PdfA3bProblems
{
    internal static Diagnostic Encrypted() => Error(
        "SPDF-PDFA-001", "/pdf/trailer", "The file is encrypted, which PDF/A forbids.", "Remove the encryption.");

    internal static Diagnostic Structure(string path, string message) => Error(
        "SPDF-PDFA-002", path, message, "Rewrite the file, for example with AttachFacturX.");

    internal static Diagnostic Metadata(string message) => Error(
        "SPDF-PDFA-003", "/pdf/catalog/metadata", message, "Write XMP metadata with pdfaid:part 3 and pdfaid:conformance B.");

    internal static Diagnostic Colour(string message) => Error(
        "SPDF-PDFA-004", "/pdf/catalog/outputIntents", message,
        "Add a GTS_PDFA1 output intent that matches the colours, or convert the colours.");

    internal static Diagnostic Font(string path, string message) => Error(
        "SPDF-PDFA-005", path, message, "Create the PDF with all fonts embedded.");

    internal static Diagnostic Annotation(string path, string message) => Error(
        "SPDF-PDFA-006", path, message, "Set the Print flag, clear the flags that hide it and give it an appearance.");

    internal static Diagnostic Action(string path, string message) => Error(
        "SPDF-PDFA-007", path, message, "Remove the script or action.");

    internal static Diagnostic EmbeddedFile(string path, string message) => Error(
        "SPDF-PDFA-008", path, message, "Give the file /F, /UF, /AFRelationship and a MIME type, and list it in /AF.");

    internal static Diagnostic Forbidden(string path, string message) => Error(
        "SPDF-PDFA-009", path, message, "Create the PDF without this feature.");

    private static Diagnostic Error(string code, string path, string message, string fixHint) => new()
    {
        Code = code,
        Severity = DiagnosticSeverity.Error,
        Path = path,
        Message = message,
        FixHint = fixHint,
        RequirementId = "DOC-005/R3",
    };
}
