namespace SmartPdf.Core.Document;

/// <summary>
/// One bookmark. The destination is in PDF coordinates (origin at the lower left).
/// </summary>
/// <param name="Level">Nesting level, 1 at the top.</param>
/// <param name="Title">The text shown by the viewer.</param>
/// <param name="PageIndex">Zero-based page index of the destination.</param>
/// <param name="X">Left edge of the destination.</param>
/// <param name="Y">Top edge of the destination.</param>
internal sealed record OutlineEntry(int Level, string Title, int PageIndex, double X, double Y)
{
    /// <summary>Gets the structure element of the destination, needed for PDF/UA-2.</summary>
    internal StructureElement? Element { get; init; }
}
