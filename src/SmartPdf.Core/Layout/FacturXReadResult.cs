using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>The invoice that <see cref="PdfOperations.ReadFacturX"/> found in a PDF.</summary>
public sealed class FacturXReadResult
{
    internal FacturXReadResult()
    {
    }

    /// <summary>The conformance level the metadata declares; <c>null</c> if there is none or it is unknown.</summary>
    public FacturXConformanceLevel? Profile { get; init; }

    /// <summary>The name of the attached XML file, if the metadata names one.</summary>
    public string? FileName { get; init; }

    /// <summary>The XML exactly as it is embedded; empty if it could not be read.</summary>
    public ReadOnlyMemory<byte> Xml { get; init; }

    /// <summary>Problems found.</summary>
    public NodeList<Diagnostic> Diagnostics { get; init; } = [];

    /// <summary>Whether no diagnostic is an error.</summary>
    public bool Succeeded => !Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error);
}
