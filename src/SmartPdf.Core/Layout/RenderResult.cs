using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>The outcome of rendering a document.</summary>
public sealed class RenderResult
{
    internal RenderResult()
    {
    }

    /// <summary>
    /// The PDF file. It is empty if the JSON is invalid, a requested conformance profile fails or a font must not be
    /// embedded. After other errors it holds an incomplete file, for previews and debugging.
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
    /// <exception cref="PdfRenderException">
    /// Rendering did not succeed; nothing is written. Read <see cref="Pdf"/> to get an incomplete file anyway.
    /// </exception>
    public void WriteTo(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ThrowIfUnusable();
        destination.Write(Pdf.Span);
    }

    /// <summary>Saves the rendered PDF directly to <paramref name="path"/>.</summary>
    /// <param name="path">The file path to create or overwrite.</param>
    /// <exception cref="PdfRenderException">Rendering did not succeed; the file is not created or changed.</exception>
    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ThrowIfUnusable();
        using var stream = File.Create(path);
        stream.Write(Pdf.Span);
    }

    private void ThrowIfUnusable()
    {
        if (!Succeeded || Pdf.IsEmpty)
        {
            throw new PdfRenderException(Diagnostics);
        }
    }
}
