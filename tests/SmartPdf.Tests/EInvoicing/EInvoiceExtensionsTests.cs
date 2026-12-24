using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.EInvoice;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.EInvoicing;

public sealed class EInvoiceExtensionsTests
{
    [Theory]
    [Spec("EINV-001/R3")]
    [InlineData(EInvoiceProfile.FacturXMinimum, FacturXConformanceLevel.Minimum, "factur-x.xml", AttachmentRelationship.Data, "1.0")]
    [InlineData(EInvoiceProfile.FacturXBasicWL, FacturXConformanceLevel.BasicWL, "factur-x.xml", AttachmentRelationship.Data, "1.0")]
    [InlineData(EInvoiceProfile.FacturXBasic, FacturXConformanceLevel.Basic, "factur-x.xml", AttachmentRelationship.Alternative, "1.0")]
    [InlineData(EInvoiceProfile.FacturXEN16931, FacturXConformanceLevel.EN16931, "factur-x.xml", AttachmentRelationship.Alternative, "1.0")]
    [InlineData(EInvoiceProfile.XRechnung30, FacturXConformanceLevel.XRechnung, "xrechnung.xml", AttachmentRelationship.Alternative, "3.0")]
    public void WithEInvoice_AttachesTheXmlAndIdentifiesIt(
        EInvoiceProfile profile, FacturXConformanceLevel level, string fileName, AttachmentRelationship relationship, string version)
    {
        var invoice = EInvoiceSamples.Create(profile);

        var document = Document().WithEInvoice(invoice);

        var attachment = Assert.Single(document.Attachments);
        Assert.Equal((fileName, "text/xml", relationship), (attachment.Name, attachment.MimeType, attachment.Relationship));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), attachment.Modified);
        Assert.Equal(CiiXmlWriter.Write(invoice).Xml.ToArray(), document.Resources.Resolve(attachment.ResourceName)!.Value.ToArray());
        Assert.Equal(new FacturXMetadata { ConformanceLevel = level, DocumentFileName = fileName, Version = version }, document.FacturX);

        var result = SmartPdfRenderer.Render(document, LayoutDocuments.Options);
        Assert.Empty(result.Diagnostics);
        Assert.NotEmpty(result.Pdf.ToArray());
    }

    [Fact]
    [Spec("EINV-001/R3")]
    public void WithEInvoice_UpgradesPdfA2bAndKeepsTheRest()
    {
        var document = Document() with { Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1] };

        Assert.Equal(
            [ConformanceProfile.PdfA3b, ConformanceProfile.PdfUA1],
            document.WithEInvoice(EInvoiceSamples.Create()).Conformance);
        Assert.Equal([ConformanceProfile.PdfA3b], Document().WithEInvoice(EInvoiceSamples.Create()).Conformance);
    }

    [Fact]
    [Spec("EINV-001/R3")]
    public void WithEInvoice_ReplacesAnEarlierInvoiceAndKeepsOtherFiles()
    {
        var document = Document() with
        {
            Resources = [new("einvoice", ResourceSource.Inline(Encoding.UTF8.GetBytes("mine")))],
            Attachments = [new Attachment("einvoice") { Name = "notes.txt", MimeType = "text/plain", Relationship = AttachmentRelationship.Supplement }],
        };

        var twice = document
            .WithEInvoice(EInvoiceSamples.Create())
            .WithEInvoice(EInvoiceSamples.Create(EInvoiceProfile.XRechnung30));

        Assert.Equal(["notes.txt", "xrechnung.xml"], twice.Attachments.Select(static a => a.Name));
        Assert.Equal(2, twice.Resources.Count);
        Assert.Equal("mine", Encoding.UTF8.GetString(twice.Resources.Resolve("einvoice")!.Value.Span));
        Assert.Empty(SmartPdfRenderer.Render(twice, LayoutDocuments.Options).Diagnostics);
    }

    [Fact]
    [Spec("EINV-001/R3")]
    public void WithEInvoice_IsDeterministic()
    {
        var first = SmartPdfRenderer.Render(Document().WithEInvoice(EInvoiceSamples.Create()), LayoutDocuments.Options);
        var second = SmartPdfRenderer.Render(Document().WithEInvoice(EInvoiceSamples.Create()), LayoutDocuments.Options);

        Assert.Equal(first.Pdf.ToArray(), second.Pdf.ToArray());
        Assert.Contains("factur-x.xml", CosText.Latin1(first.Pdf), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("EINV-001/R3")]
    public void WithEInvoice_SurvivesTheJsonForm()
    {
        var document = Document().WithEInvoice(EInvoiceSamples.Create());

        var fromJson = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(document), LayoutDocuments.Options);

        Assert.Equal(SmartPdfRenderer.Render(document, LayoutDocuments.Options).Pdf.ToArray(), fromJson.Pdf.ToArray());
    }

    [Fact]
    [Spec("EINV-001/R3")]
    public void InvalidInvoice_ProducesNoPdfAndSaysWhy()
    {
        var invalid = EInvoiceSamples.Create() with { CurrencyCode = "EURO" };

        var document = Document().WithEInvoice(EInvoiceSamples.Create()).WithEInvoice(invalid);
        var result = SmartPdfRenderer.Render(document, LayoutDocuments.Options);

        Assert.Empty(document.Attachments);
        Assert.Empty(result.Pdf.ToArray());
        Assert.False(result.Succeeded);
        Assert.Equal(("SPDF-EINV-002", "/eInvoice/currencyCode"), (result.Diagnostics[0].Code, result.Diagnostics[0].Path));

        // A later valid invoice leaves nothing of the failed one behind.
        var repaired = SmartPdfRenderer.Render(document.WithEInvoice(EInvoiceSamples.Create()), LayoutDocuments.Options);
        Assert.Empty(repaired.Diagnostics);
    }

    private static PdfDocument Document() => new()
    {
        Title = "Invoice",
        Language = "en",
        Sections = [new Section { Content = [new Paragraph("Total: 462.00 €")] }],
    };
}
