using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>The outcome of <see cref="PdfOperations.Split"/>.</summary>
public sealed class SplitResult
{
    internal SplitResult()
    {
    }

    /// <summary>One single-page PDF for each page, in order. Empty if the input cannot be used.</summary>
    public NodeList<OperationResult> Pages { get; init; } = [];

    /// <summary>The problems with the input and those of every page.</summary>
    public NodeList<Diagnostic> Diagnostics { get; init; } = [];

    /// <summary>Whether no diagnostic is an error.</summary>
    public bool Succeeded => !Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error);
}
