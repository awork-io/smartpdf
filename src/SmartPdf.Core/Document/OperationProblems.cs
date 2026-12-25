using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Document;

/// <summary>The diagnostics of operations on existing PDFs.</summary>
internal static class OperationProblems
{
    internal static Diagnostic CannotOpen(string path, string reason) => Error(
        "SPDF-OPS-001", path, $"The file cannot be opened. {reason}", "Pass a complete, unencrypted PDF.", "DOC-004/R1");

    internal static Diagnostic NoPages(string path) => Error(
        "SPDF-OPS-002", path, "There are no pages to work with.", "Pass at least one file and page.", "DOC-004/R1");

    internal static Diagnostic PageOutOfRange(string path, int number, int count) => Error(
        "SPDF-OPS-003", path, $"There is no page {number}.", $"Use page numbers from 1 to {count}.", "DOC-004/R2");

    internal static Diagnostic NotCarriedOver(string path, string what) => Warning(
        "SPDF-OPS-004", path, $"Not carried over: {what}.", "Keep the source file if you need them.", "DOC-004/R1");

    internal static Diagnostic FieldsFlattened(string path) => Warning(
        "SPDF-OPS-005", path, "Form fields were flattened: their appearance stays, they cannot be filled in.",
        "Fill the fields before this step.", "DOC-004/R1");

    internal static Diagnostic LinksRemoved(string path) => Warning(
        "SPDF-OPS-006", path, "Links to pages that were left out were removed.",
        "Keep the linked pages if the links matter.", "DOC-004/R2");

    internal static Diagnostic SignaturesInvalidated(string path) => Warning(
        "SPDF-OPS-007", path, "The file is signed; rewriting it invalidates its signatures.",
        "Sign the result again.", "DOC-004/R1");

    internal static Diagnostic Unreadable(string path, string reason) => Error(
        "SPDF-OPS-008", path, $"Part of the file cannot be read, so the result is incomplete. {reason}",
        "Repair the file, for example with qpdf.", "DOC-004/R1");

    internal static Diagnostic TooLarge(string path, string reason) => Error(
        "SPDF-OPS-009", path, reason, "Use fewer pages or smaller files.", "DOC-004/R2");

    private static Diagnostic Error(string code, string path, string message, string fixHint, string requirement) => new()
    {
        Code = code,
        Severity = DiagnosticSeverity.Error,
        Path = path,
        Message = message,
        FixHint = fixHint,
        RequirementId = requirement,
    };

    private static Diagnostic Warning(string code, string path, string message, string fixHint, string requirement) =>
        Error(code, path, message, fixHint, requirement) with { Severity = DiagnosticSeverity.Warning };
}
