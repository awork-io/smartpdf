namespace SmartPdf.Core.Document;

/// <summary>
/// A file to embed in the document.
/// </summary>
/// <param name="Name">The file name.</param>
/// <param name="MimeType">The MIME type.</param>
/// <param name="Relationship">The PDF name of the <c>/AFRelationship</c> entry, such as <c>Alternative</c>.</param>
/// <param name="Data">The bytes, or <c>null</c> when they could not be loaded.</param>
internal sealed record EmbeddedFile(string Name, string MimeType, string Relationship, ReadOnlyMemory<byte>? Data)
{
    /// <summary>Gets what the file contains.</summary>
    internal string? Description { get; init; }

    /// <summary>Gets when the file was last changed.</summary>
    internal DateTimeOffset? Modified { get; init; }

    /// <summary>Gets why there are no bytes.</summary>
    internal string? DataError { get; init; }
}
