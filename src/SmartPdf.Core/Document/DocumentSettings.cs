namespace SmartPdf.Core.Document;

/// <summary>
/// The standards a written file declares. Whether the document actually meets them is checked by the
/// conformance layer.
/// </summary>
/// <param name="PdfA2b">Identify as PDF/A-2b and embed an sRGB output intent.</param>
/// <param name="PdfUA1">Identify as PDF/UA-1 and always write a structure tree.</param>
internal sealed record DocumentSettings(bool PdfA2b, bool PdfUA1);
