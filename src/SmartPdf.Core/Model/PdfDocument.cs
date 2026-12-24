using SmartPdf.Core.Conformance;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Model;

/// <summary>
/// Root of the declarative document tree.
/// </summary>
public sealed record PdfDocument
{
    /// <summary>Document title, shown by viewers and written to the metadata.</summary>
    public required string Title { get; init; }

    /// <summary>Primary language as a BCP 47 tag, for example <c>en-US</c>.</summary>
    public required string Language { get; init; }

    /// <summary>Document author.</summary>
    public string? Author { get; init; }

    // The JSON source generator passes null for absent init properties, so each non-null default is restored here.

    /// <summary>Standards the output must meet.</summary>
    public NodeList<ConformanceProfile> Conformance { get; init => field = value ?? []; } = [];

    /// <summary>Default text styles.</summary>
    public Theme? Theme { get; init; }

    /// <summary>Fonts and images, referenced by logical name.</summary>
    public ResourceMap Resources { get; init => field = value ?? []; } = [];

    /// <summary>Files embedded in the document.</summary>
    public NodeList<Attachment> Attachments { get; init => field = value ?? []; } = [];

    /// <summary>Identifies the document as a Factur-X invoice. Requires PDF/A-3b and the XML as an attachment.</summary>
    public FacturXMetadata? FacturX { get; init; }

    /// <summary>Page sequences in reading order.</summary>
    public NodeList<Section> Sections { get; init => field = value ?? []; } = [];

    // Problems found while a package built a part of the document, such as the e-invoice XML. The renderer reports them
    // with its own. Not part of the JSON form.
    internal NodeList<Diagnostic> AttachedDiagnostics { get; init => field = value ?? []; } = [];
}
