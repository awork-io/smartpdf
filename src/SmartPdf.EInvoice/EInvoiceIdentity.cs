using SmartPdf.Core.Model;

namespace SmartPdf.EInvoice;

/// <summary>How a profile is named in the XML, the XMP metadata and the attachment.</summary>
/// <param name="Guideline">Specification identifier in the XML (BT-24).</param>
/// <param name="Level">Conformance level in the XMP metadata.</param>
/// <param name="FileName">Name of the attached XML.</param>
/// <param name="Relationship">How the XML relates to the pages.</param>
/// <param name="Version">Version in the XMP metadata.</param>
internal sealed record EInvoiceIdentity(
    string Guideline, FacturXConformanceLevel Level, string FileName, AttachmentRelationship Relationship, string Version)
{
    internal const string FacturXFileName = "factur-x.xml";

    internal const string XRechnungFileName = "xrechnung.xml";

    // An unknown profile is reported by the rules; it is named like EN 16931 so that the document stays complete.
    internal static EInvoiceIdentity Of(EInvoiceProfile profile) => profile switch
    {
        EInvoiceProfile.FacturXMinimum => new(
            "urn:factur-x.eu:1p0:minimum", FacturXConformanceLevel.Minimum, FacturXFileName, AttachmentRelationship.Data, "1.0"),
        EInvoiceProfile.FacturXBasicWL => new(
            "urn:factur-x.eu:1p0:basicwl", FacturXConformanceLevel.BasicWL, FacturXFileName, AttachmentRelationship.Data, "1.0"),
        EInvoiceProfile.FacturXBasic => new(
            "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic",
            FacturXConformanceLevel.Basic, FacturXFileName, AttachmentRelationship.Alternative, "1.0"),
        EInvoiceProfile.XRechnung30 => new(
            "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0",
            FacturXConformanceLevel.XRechnung, XRechnungFileName, AttachmentRelationship.Alternative, "3.0"),
        _ => new(
            "urn:cen.eu:en16931:2017", FacturXConformanceLevel.EN16931, FacturXFileName, AttachmentRelationship.Alternative, "1.0"),
    };
}
