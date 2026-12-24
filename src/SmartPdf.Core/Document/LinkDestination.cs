namespace SmartPdf.Core.Document;

/// <summary>
/// A place in the document that links lead to, in PDF coordinates (origin at the lower left).
/// </summary>
/// <param name="pageIndex">Zero-based page index.</param>
/// <param name="x">Left edge.</param>
/// <param name="y">Top edge.</param>
internal sealed class LinkDestination(int pageIndex, double x, double y)
{
    internal int PageIndex { get; } = pageIndex;

    internal double X { get; } = x;

    internal double Y { get; } = y;

    /// <summary>
    /// Gets or sets the structure element there, needed for PDF/UA-2. It is known only when all pages are painted.
    /// </summary>
    internal StructureElement? Element { get; set; }
}
