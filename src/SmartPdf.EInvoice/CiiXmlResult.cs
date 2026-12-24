using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.EInvoice;

/// <summary>The outcome of writing an invoice as XML.</summary>
public sealed class CiiXmlResult
{
    /// <summary>UTF-8 XML without byte order mark. Empty when a diagnostic is an error.</summary>
    public ReadOnlyMemory<byte> Xml { get; init; }

    /// <summary>Business rules the invoice breaks. Paths are JSON Pointers into the invoice.</summary>
    public NodeList<Diagnostic> Diagnostics { get; init; } = [];

    /// <summary>Whether no diagnostic is an error.</summary>
    public bool Succeeded => !Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error);
}
