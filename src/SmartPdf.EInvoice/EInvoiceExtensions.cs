using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;

namespace SmartPdf.EInvoice;

/// <summary>Turns a document into a hybrid e-invoice.</summary>
public static class EInvoiceExtensions
{
    private const string ResourceName = "SmartPdf.EInvoice/xml";

    private const string CodePrefix = "SPDF-EINV-";

    /// <summary>
    /// Returns the document with the invoice XML attached, PDF/A-3b instead of PDF/A-2b, and the Factur-X identification.
    /// An attached <c>factur-x.xml</c> or <c>xrechnung.xml</c> is replaced. The pages are not changed, so they must show
    /// the same invoice.
    /// <para>
    /// When the invoice has errors, no XML is attached. Rendering then produces no PDF and reports them, with paths under
    /// <c>/eInvoice</c>.
    /// </para>
    /// </summary>
    /// <param name="document">The pages of the invoice.</param>
    /// <param name="invoice">The data of the invoice.</param>
    /// <returns>A new document.</returns>
    public static PdfDocument WithEInvoice(this PdfDocument document, EInvoice invoice)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(invoice);
        var xml = CiiXmlWriter.Write(invoice);
        var identity = EInvoiceIdentity.Of(invoice.Profile);

        var resources = document.Resources.Where(static entry => entry.Key != ResourceName).ToList();
        var attachments = document.Attachments
            .Where(static file => file.Name is not (EInvoiceIdentity.FacturXFileName or EInvoiceIdentity.XRechnungFileName))
            .ToList();
        if (xml.Succeeded)
        {
            resources.Add(new(ResourceName, ResourceSource.Inline(xml.Xml)));
            attachments.Add(new Attachment(ResourceName)
            {
                Name = identity.FileName,
                MimeType = "text/xml",
                Relationship = identity.Relationship,
                Description = "Structured invoice data",
                Modified = new DateTimeOffset(invoice.IssueDate, TimeOnly.MinValue, TimeSpan.Zero),
            });
        }

        return document with
        {
            Conformance = [.. WithPdfA3b(document.Conformance)],
            Resources = ResourceMap.Create([.. resources]),
            Attachments = [.. attachments],
            FacturX = new FacturXMetadata
            {
                ConformanceLevel = identity.Level,
                DocumentFileName = identity.FileName,
                Version = identity.Version,
            },
            AttachedDiagnostics =
            [
                .. document.AttachedDiagnostics.Where(static d => !d.Code.StartsWith(CodePrefix, StringComparison.Ordinal)),
                .. xml.Diagnostics.Select(static d => d with { Path = "/eInvoice" + d.Path }),
            ],
        };
    }

    private static List<ConformanceProfile> WithPdfA3b(IReadOnlyList<ConformanceProfile> declared)
    {
        var profiles = declared
            .Select(static profile => profile.HasFlag(ConformanceProfile.PdfA2b)
                ? (profile & ~ConformanceProfile.PdfA2b) | ConformanceProfile.PdfA3b
                : profile)
            .ToList();
        if (!profiles.Any(static profile => profile.HasFlag(ConformanceProfile.PdfA3b)))
        {
            profiles.Add(ConformanceProfile.PdfA3b);
        }

        return profiles;
    }
}
