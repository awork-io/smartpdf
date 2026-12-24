using SmartPdf.Core.Cos;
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

    /// <summary>
    /// The underlying COS revision, suitable for passing to <c>SmartPdf.Signatures.PdfSigner.Sign</c>.
    /// Null when no PDF was produced.
    /// </summary>
    public CosRevision? Revision { get; init; }

    /// <summary>Problems found while rendering.</summary>
    public NodeList<Diagnostic> Diagnostics { get; init; } = [];

    /// <summary>Where every node ended up.</summary>
    public LayoutReport Layout { get; init; } = new();

    /// <summary>Whether no diagnostic is an error.</summary>
    public bool Succeeded => !Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>Writes the rendered PDF bytes to <paramref name="destination"/> without copying.</summary>
    /// <param name="destination">The writable stream to receive the PDF bytes.</param>
    /// <exception cref="PdfRenderException">No PDF bytes were produced.</exception>
    public void WriteTo(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (Pdf.IsEmpty)
        {
            throw new PdfRenderException(Diagnostics);
        }

        destination.Write(Pdf.Span);
    }

    /// <summary>Saves the rendered PDF directly to <paramref name="path"/>.</summary>
    /// <param name="path">The file path to create or overwrite.</param>
    /// <exception cref="PdfRenderException">No PDF bytes were produced.</exception>
    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (Pdf.IsEmpty)
        {
            throw new PdfRenderException(Diagnostics);
        }

        using var stream = File.Create(path);
        stream.Write(Pdf.Span);
    }
}
