namespace SmartPdf.Core.Model;

/// <summary>
/// Identifies the document as a Factur-X (ZUGFeRD) invoice: a PDF/A-3b file with the invoice as an attached XML file.
/// SmartPdf does not read the XML.
/// </summary>
public sealed record FacturXMetadata
{
    /// <summary>The profile the attached XML follows.</summary>
    public required FacturXConformanceLevel ConformanceLevel { get; init; }

    // The JSON source generator passes null for absent init properties, so each non-null default is restored here.

    /// <summary>Name of the attachment that holds the XML.</summary>
    public string DocumentFileName { get; init => field = value ?? "factur-x.xml"; } = "factur-x.xml";

    /// <summary>Version of the Factur-X XML schema.</summary>
    public string Version { get; init => field = value ?? "1.0"; } = "1.0";

    /// <summary>Type of the hybrid document.</summary>
    public string DocumentType { get; init => field = value ?? "INVOICE"; } = "INVOICE";
}
