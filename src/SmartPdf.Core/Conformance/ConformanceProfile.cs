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
}
