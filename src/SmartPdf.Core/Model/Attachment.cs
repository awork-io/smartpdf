namespace SmartPdf.Core.Model;

/// <summary>
/// A file embedded in the document, such as the XML of an e-invoice.
/// </summary>
/// <param name="ResourceName">Logical name of the file's bytes in <see cref="PdfDocument.Resources"/>.</param>
public sealed record Attachment(string ResourceName)
{
    /// <summary>File name shown to the reader, for example <c>factur-x.xml</c>. Unique within the document.</summary>
    public required string Name { get; init; }

    /// <summary>MIME type, for example <c>text/xml</c>.</summary>
    public required string MimeType { get; init; }

    /// <summary>How the file relates to the document.</summary>
    public required AttachmentRelationship Relationship { get; init; }

    /// <summary>What the file contains. PDF/UA-2 requires it.</summary>
    public string? Description { get; init; }

    /// <summary>
    /// When the file was last changed. Without it, 1 January 1970 is written so that the output stays deterministic.
    /// </summary>
    public DateTimeOffset? Modified { get; init; }
}
