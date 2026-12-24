namespace SmartPdf.Core.Document;

/// <summary>
/// One annotation on a page, as a kid of the structure element it belongs to.
/// </summary>
/// <param name="PageIndex">Zero-based page index.</param>
/// <param name="Index">Index among the annotations of that page.</param>
internal sealed record AnnotationReference(int PageIndex, int Index);
