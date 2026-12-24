namespace SmartPdf.Core.Document;

/// <summary>
/// A clickable area of a page. The rectangle is in PDF coordinates (origin at the lower left).
/// </summary>
/// <param name="X">Left edge.</param>
/// <param name="Y">Bottom edge.</param>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
/// <param name="Uri">The target outside the document, in printable ASCII; <c>null</c> for a destination.</param>
/// <param name="Contents">Description of the link for screen readers.</param>
/// <param name="Element">The <c>/Link</c> structure element that owns the annotation.</param>
internal sealed record LinkAnnotation(
    double X,
    double Y,
    double Width,
    double Height,
    string? Uri,
    string Contents,
    StructureElement Element) : PageAnnotation(Element)
{
    /// <summary>Gets the target in the document, if there is no <see cref="Uri"/>.</summary>
    internal LinkDestination? Destination { get; init; }
}
