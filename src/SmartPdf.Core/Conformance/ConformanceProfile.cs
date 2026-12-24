namespace SmartPdf.Core.Conformance;

/// <summary>
/// Standards a document must meet. Values can be combined.
/// </summary>
[Flags]
public enum ConformanceProfile
{
    /// <summary>No conformance requirement.</summary>
    None = 0,

    /// <summary>PDF/A-2b (ISO 19005-2), long-term archiving.</summary>
    PdfA2b = 1,

    /// <summary>PDF/UA-1 (ISO 14289-1), accessibility.</summary>
    PdfUA1 = 2,

    /// <summary>PDF/A-3b (ISO 19005-3), archiving with embedded files, as used by Factur-X and ZUGFeRD.</summary>
    PdfA3b = 4,

    /// <summary>PDF/A-4 (ISO 19005-4), archiving based on PDF 2.0.</summary>
    PdfA4 = 8,

    /// <summary>PDF/UA-2 (ISO 14289-2), accessibility based on PDF 2.0.</summary>
    PdfUA2 = 16,
}
