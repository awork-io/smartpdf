namespace SmartPdf.Core.Cos;

/// <summary>
/// A page of an existing PDF, with the attributes it inherits from the page tree already applied.
/// </summary>
public sealed class CosPage
{
    internal CosPage(CosIndirectReference reference, CosDictionary dictionary)
    {
        Reference = reference;
        Dictionary = dictionary;
    }

    /// <summary>Gets the reference of the page object.</summary>
    public CosIndirectReference Reference { get; }

    /// <summary>Gets the page dictionary as it is in the file, without inherited entries.</summary>
    public CosDictionary Dictionary { get; }

    /// <summary>Gets the own or inherited <c>/MediaBox</c>, or <c>null</c> when the file has no valid one.</summary>
    public CosRectangle? MediaBox { get; internal init; }

    /// <summary>Gets the own or inherited <c>/CropBox</c>, or <see cref="MediaBox"/> when there is none.</summary>
    public CosRectangle? CropBox { get; internal init; }

    /// <summary>Gets the own or inherited clockwise <c>/Rotate</c>: 0, 90, 180 or 270.</summary>
    public int Rotate { get; internal init; }

    /// <summary>Gets the own or inherited <c>/Resources</c>, empty when there are none.</summary>
    public CosDictionary Resources { get; internal init; } = [];

    /// <summary>
    /// Gets the content streams in drawing order. Their data is still encoded as their <c>/Filter</c> says; use
    /// <see cref="CosDocument.TryDecodeStream"/>.
    /// </summary>
    public IReadOnlyList<CosStream> Contents { get; internal init; } = [];
}
