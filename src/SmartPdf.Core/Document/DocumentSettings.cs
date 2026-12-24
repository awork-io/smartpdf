namespace SmartPdf.Core.Document;

/// <summary>
/// The standards a written file declares. Whether the document actually meets them is checked by the
/// conformance layer.
/// </summary>
/// <param name="PdfA2b">Identify as PDF/A-2b.</param>
/// <param name="PdfUA1">Identify as PDF/UA-1.</param>
internal sealed record DocumentSettings(bool PdfA2b, bool PdfUA1)
{
    /// <summary>Gets a value indicating whether to identify as PDF/A-3b.</summary>
    internal bool PdfA3b { get; init; }

    /// <summary>Gets a value indicating whether to identify as PDF/A-4.</summary>
    internal bool PdfA4 { get; init; }

    /// <summary>Gets a value indicating whether to identify as PDF/UA-2.</summary>
    internal bool PdfUA2 { get; init; }

    /// <summary>Gets a value indicating whether an archival profile needs the sRGB output intent.</summary>
    internal bool PdfA => PdfA2b || PdfA3b || PdfA4;

    /// <summary>Gets a value indicating whether an accessibility profile needs a structure tree.</summary>
    internal bool PdfUA => PdfUA1 || PdfUA2;

    /// <summary>Gets a value indicating whether the file is PDF 2.0.</summary>
    internal bool Pdf20 => PdfA4 || PdfUA2;
}
