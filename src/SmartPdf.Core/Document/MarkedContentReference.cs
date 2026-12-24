namespace SmartPdf.Core.Document;

/// <summary>
/// One marked content sequence on a page.
/// </summary>
/// <param name="PageIndex">Zero-based page index.</param>
/// <param name="Mcid">Marked content identifier, unique on that page.</param>
internal sealed record MarkedContentReference(int PageIndex, int Mcid);
