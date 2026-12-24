namespace SmartPdf.Core.Layout;

/// <summary>Where a block with an identifier ended up.</summary>
/// <param name="NodePath">JSON Pointer to the block.</param>
/// <param name="PageIndex">Zero-based index of the page its first part is on.</param>
/// <param name="X">Left edge of that part.</param>
/// <param name="Y">Top edge of that part, from the top of the page.</param>
internal sealed record LinkAnchor(string NodePath, int PageIndex, double X, double Y);
