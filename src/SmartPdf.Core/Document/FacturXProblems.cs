using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Document;

/// <summary>The diagnostics of attaching and reading the XML of a Factur-X invoice.</summary>
internal static class FacturXProblems
{
    internal static Diagnostic BadFileName(string name) => Error(
        "SPDF-ATT-001", "/options/documentFileName", $"'{name}' is not a plain file name.",
        "Use a name such as factur-x.xml.", "DOC-005/R1");

    internal static Diagnostic BadValue(string path, string what) => Error(
        "SPDF-FX-003", path, $"The {what} is missing or unknown.",
        "Leave the option unset for the default, or set a value.", "DOC-005/R1");

    internal static Diagnostic UnknownLevel(string? level) => Error(
        "SPDF-FX-003", "/pdf/catalog/metadata", $"The conformance level '{level}' is unknown.",
        "Read the profile from the XML.", "DOC-005/R2") with
    { Severity = DiagnosticSeverity.Warning };

    internal static Diagnostic NotFacturX() => Error(
        "SPDF-FX-004", "/pdf/catalog/metadata", "The file has no Factur-X metadata.",
        "Pass a Factur-X or ZUGFeRD 2.1+ invoice.", "DOC-005/R2");

    internal static Diagnostic NoAttachedXml(string name) => Error(
        "SPDF-FX-005", "/pdf/catalog", $"There is no attached file named '{name}'.",
        "Create the invoice again with its XML attached.", "DOC-005/R2");

    internal static Diagnostic UnreadableXml(string name, string reason) => Error(
        "SPDF-FX-006", "/pdf/catalog", $"The attached file '{name}' cannot be decoded. {reason}",
        "Repair the file, for example with qpdf.", "DOC-005/R2");

    internal static Diagnostic NoXml() => Error(
        "SPDF-FX-007", "/invoiceXml", "There is no XML to attach.", "Pass the invoice XML.", "DOC-005/R1");

    private static Diagnostic Error(string code, string path, string message, string fixHint, string requirement) => new()
    {
        Code = code,
        Severity = DiagnosticSeverity.Error,
        Path = path,
        Message = message,
        FixHint = fixHint,
        RequirementId = requirement,
    };
}
