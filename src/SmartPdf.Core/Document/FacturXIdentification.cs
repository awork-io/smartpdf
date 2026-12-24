namespace SmartPdf.Core.Document;

/// <summary>
/// What the XMP metadata says about an embedded Factur-X invoice.
/// </summary>
/// <param name="DocumentFileName">The name of the attached XML file.</param>
/// <param name="ConformanceLevel">The XMP value of the level, such as <c>EN 16931</c>; <c>null</c> when unknown.</param>
/// <param name="Version">The version of the XML schema.</param>
/// <param name="DocumentType">The type of the document, such as <c>INVOICE</c>.</param>
internal sealed record FacturXIdentification(string DocumentFileName, string? ConformanceLevel, string Version, string DocumentType);
