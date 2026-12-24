namespace SmartPdf.Core.Document;

/// <summary>
/// An annotation of a page: a link or a form field.
/// </summary>
/// <param name="Element">The structure element that owns the annotation.</param>
internal abstract record PageAnnotation(StructureElement Element);
