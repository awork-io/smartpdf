using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>The outcome of rendering a document.</summary>
public sealed class RenderResult
{
    /// <summary>
    /// The PDF file. It is empty only if the JSON is invalid, a requested conformance profile fails.
    /// </summary>
    public ReadOnlyMemory<byte> Pdf { get; init; }

    /// <summary>Problems found while rendering.</summary>
    public NodeList<Diagnostic> Diagnostics { get; init; } = [];

    /// <summary>Where every node ended up.</summary>
    public LayoutReport Layout { get; init; } = new();

    /// <summary>Whether no diagnostic is an error.</summary>
    public bool Succeeded => !Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error);
}
