using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.EInvoice;
using SmartPdf.Tests;
using SmartPdf.Tests.EInvoicing;
using SmartPdf.Tests.Showcase;
using Xunit;

namespace SmartPdf.Conformance;

// Inside the namespace, so that the name wins over the namespace SmartPdf.EInvoice.
using EInvoice = SmartPdf.EInvoice.EInvoice;

/// <summary>E-invoices against Mustang (XSD, Schematron, PDF/A, XMP), veraPDF and qpdf.</summary>
public sealed class EInvoiceConformanceTests
{
    [ValidatorFact("mustang")]
    [Spec("EINV-001/R4")]
    public void ShowcaseHybridInvoice_PassesMustangVeraPdfAndQpdf()
    {
        var result = SmartPdfRenderer.Render(
            InvoiceShowcase.Create().WithEInvoice(InvoiceShowcase.CreateEInvoice()), InvoiceShowcase.Options);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Layout.Pages.Count);
        var pdf = result.Revision!;
        AssertValid(pdf.Bytes, ".pdf");
        Assert.Empty(VeraPdf.Failures(pdf, "3b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
        AssertShowsTheTotalItDeclares(pdf);
    }

    [ValidatorFact("mustang")]
    [Spec("EINV-001/R3")]
    public void EveryProfileAsHybridPdf_PassesMustangVeraPdfAndQpdf()
    {
        foreach (var profile in Enum.GetValues<EInvoiceProfile>())
        {
            var result = SmartPdfRenderer.Render(
                InvoiceShowcase.Create().WithEInvoice(InvoiceShowcase.CreateEInvoice() with { Profile = profile }), InvoiceShowcase.Options);

            Assert.Empty(result.Diagnostics);
            AssertValid(result.Pdf, ".pdf");
            Assert.Empty(VeraPdf.Failures(result.Revision!, "3b"));
            PdfValidators.AssertQpdfClean(result.Revision!);
        }
    }

    [ValidatorFact("mustang")]
    [Spec("EINV-001/R5")]
    public void XRechnungXml_PassesMustang()
    {
        AssertValid(Xml(EInvoiceSamples.Create(EInvoiceProfile.XRechnung30)), ".xml");
        AssertValid(Xml(InvoiceShowcase.CreateEInvoice() with { Profile = EInvoiceProfile.XRechnung30, BuyerReference = "04011000-12345-34" }), ".xml");
    }

    [ValidatorFact("mustang")]
    [Spec("EINV-001/R2")]
    public void XmlOfEveryProfileAndVariant_PassesMustang()
    {
        foreach (var profile in Enum.GetValues<EInvoiceProfile>())
        {
            var sample = EInvoiceSamples.Create(profile);
            EInvoice[] variants =
            [
                sample,
                sample with { TypeCode = EInvoiceTypeCode.CreditNote },
                sample with
                {
                    Allowances = [new EInvoiceAllowanceCharge { Reason = "Discount", Percent = 2.5m, VatRate = 19 }],
                    Charges = [new EInvoiceAllowanceCharge { Reason = "Shipping", Amount = 4.90m, VatRate = 7 }],
                },
                Untaxed(sample, EInvoiceVatCategory.ZeroRated),
                Untaxed(sample, EInvoiceVatCategory.Exempt) with { ExemptionReason = "Exempt under § 4 UStG" },
                Untaxed(sample, EInvoiceVatCategory.ReverseCharge),
            ];

            foreach (var invoice in variants)
            {
                AssertValid(Xml(invoice), ".xml");
            }
        }
    }

    // The oracle has to be able to say no, otherwise a green run proves nothing.
    [ValidatorFact("mustang")]
    [Spec("EINV-001/R5")]
    public void Mustang_RejectsAnInvoiceThatBreaksABusinessRule()
    {
        var xml = Encoding.UTF8.GetString(Xml(EInvoiceSamples.Create(EInvoiceProfile.XRechnung30)).Span);
        var broken = xml.Replace("<ram:BuyerReference>04011000-12345-34</ram:BuyerReference>", string.Empty, StringComparison.Ordinal);
        Assert.NotEqual(xml, broken);

        var (valid, errors, _) = Mustang.Validate(Encoding.UTF8.GetBytes(broken), ".xml");

        Assert.False(valid);
        Assert.Contains(errors, static e => e.Contains("BR-DE-15", StringComparison.Ordinal));
    }

    private static EInvoice Untaxed(EInvoice invoice, EInvoiceVatCategory category) => invoice with
    {
        Lines = [.. invoice.Lines.Select(line => line with { VatCategory = category, VatRate = 0 })],
    };

    private static ReadOnlyMemory<byte> Xml(EInvoice invoice)
    {
        var result = CiiXmlWriter.Write(invoice);
        Assert.Empty(result.Diagnostics);
        return result.Xml;
    }

    private static void AssertValid(ReadOnlyMemory<byte> bytes, string extension)
    {
        var (valid, errors, report) = Mustang.Validate(bytes, extension);

        Assert.True(valid && errors.Count == 0, report);
    }

    private static void AssertShowsTheTotalItDeclares(CosRevision pdf) => PdfValidators.WithFile(pdf, static path =>
    {
        var (exitCode, text, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-layout", path, "-");

        Assert.True(exitCode == 0, error);
        Assert.Contains("71,578.14", text, StringComparison.Ordinal);
    });
}
