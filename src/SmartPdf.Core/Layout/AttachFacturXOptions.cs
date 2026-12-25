namespace SmartPdf.Core.Layout;

/// <summary>How <see cref="PdfOperations.AttachFacturX"/> embeds an invoice. The defaults suit ZUGFeRD 2.x and Factur-X 1.0.</summary>
/// <param name="DocumentFileName">
/// Name of the attached XML; by default <c>factur-x.xml</c>, or <c>xrechnung.xml</c> for XRechnung.
/// </param>
/// <param name="Version">The <c>fx:Version</c> value; by default <c>1.0</c>, or <c>3.0</c> for XRechnung.</param>
/// <param name="DocumentType">The <c>fx:DocumentType</c> value; by default <c>INVOICE</c>.</param>
/// <param name="FixLinkAnnotationPrintFlags">
/// Sets the Print flag on link annotations, which PDF/A requires and many generators leave out.
/// </param>
/// <param name="ValidatePdfA3b">Runs <see cref="PdfOperations.CheckPdfA3b"/> on the result; its errors fail the operation.</param>
public sealed record AttachFacturXOptions(
    string? DocumentFileName = null,
    string? Version = null,
    string? DocumentType = null,
    bool FixLinkAnnotationPrintFlags = true,
    bool ValidatePdfA3b = true);
