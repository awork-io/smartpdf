using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Operations;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>Factur-X on PDFs that already exist, and the in-process PDF/A-3b check, against the validators.</summary>
public sealed class ExistingPdfFacturXConformanceTests
{
    // As written, with compressed cross-references, and linearized.
    private static readonly string[]?[] Rewrites = [null, ["--object-streams=generate"], ["--linearize"]];

    [ValidatorFact("verapdf")]
    [Spec("DOC-005/R1")]
    [Spec("DOC-005/R4")]
    public void PlainInvoice_BecomesPdfA3bFacturX()
    {
        var xml = InvoicePdfs.Xml();
        foreach (var rewrite in Rewrites)
        {
            var plain = Rewritten(InvoicePdfs.Plain(), rewrite);
            // The source is not PDF/A: among others its link has no Print flag.
            Assert.Contains("6.3.2/1", Failures(plain));

            var result = Pdf.AttachFacturX(plain, xml, FacturXConformanceLevel.EN16931);

            Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(static d => $"{d.Code} {d.Path} {d.Message}")));
            Assert.Empty(Pdf.CheckPdfA3b(result.Pdf));
            var read = Pdf.ReadFacturX(result.Pdf);
            Assert.Equal(FacturXConformanceLevel.EN16931, read.Profile);
            Assert.Equal(xml, read.Xml.ToArray());
            Assert.Empty(VeraPdf.Failures(result.Revision!, "3b"));
            PdfValidators.AssertQpdfClean(result.Revision!);
            AssertMustangValid(result.Pdf);

            // qpdf rewrites the result as other software would; it must still be readable.
            Assert.Equal(xml, Pdf.ReadFacturX(Rewritten(result.Pdf.ToArray(), ["--object-streams=generate"])).Xml.ToArray());
        }
    }

    [ValidatorFact("mutool")]
    [Spec("DOC-005/R1")]
    public void PlainInvoice_LooksTheSameAfterwards()
    {
        var plain = InvoicePdfs.Plain();

        var result = Pdf.AttachFacturX(plain, InvoicePdfs.Xml());

        for (var page = 1; page <= 2; page++)
        {
            Assert.Equal(0, MuPdf.Render(result.Revision!, page).DifferenceTo(MuPdf.Render(Revision(plain), page)));
        }
    }

    [ValidatorFact("verapdf")]
    [Spec("DOC-005/R1")]
    public void UaAndTaggedInvoices_KeepTheirConformance()
    {
        var rendered = Pdf.Render(new SmartPdf.Core.Model.PdfDocument
        {
            Title = "Accessible invoice",
            Language = "en",
            Conformance = [SmartPdf.Core.Conformance.ConformanceProfile.PdfUA1],
            Sections = [new Section { Content = [new Heading(1, "Invoice"), new Paragraph("Total 100 EUR")] }],
        });

        var result = Pdf.AttachFacturX(rendered.Pdf, InvoicePdfs.Xml());

        Assert.True(result.Succeeded);
        Assert.Empty(VeraPdf.Failures(result.Revision!, "3b"));
        Assert.Empty(VeraPdf.Failures(result.Revision!, "ua1"));
    }

    [ValidatorFact("verapdf")]
    [Spec("DOC-005/R3")]
    public void WhatTheCheckRejects_VeraPdfRejectsToo()
    {
        Assert.Empty(Failures(PdfA3bCases.Compliant()));
        foreach (var (name, pdf, _, _) in PdfA3bCases.Broken())
        {
            // The check is stricter in one case: veraPDF only looks at fonts that content selects.
            if (name is "unembedded font")
            {
                Assert.NotEmpty(Failures(SelectingTheAddedFont(pdf)));
                continue;
            }

            Assert.True(Failures(pdf).Count > 0, $"veraPDF accepts: {name}");
        }
    }

    private static byte[] SelectingTheAddedFont(byte[] pdf) => InvoicePdfs.Changed(pdf, (document, write) =>
    {
        var page = InvoicePdfs.Without(document.Pages[1].Dictionary);
        var existing = document.Resolve(page["Contents"]) is CosArray array ? [.. array] : new List<CosObject> { page["Contents"] };
        existing.Add(write(null, new CosStream("BT /Helv 12 Tf 10 10 Td (x) Tj ET"u8.ToArray())));
        page["Contents"] = new CosArray(existing);
        write(document.Pages[1].Reference, page);
    });

    private static IReadOnlyList<string> Failures(byte[] pdf) => VeraPdf.Failures(Revision(pdf), "3b");

    private static CosRevision Revision(byte[] pdf) => new(pdf, 0, 0, [], []);

    private static void AssertMustangValid(ReadOnlyMemory<byte> pdf)
    {
        var (valid, errors, report) = Mustang.Validate(pdf, ".pdf");

        Assert.True(valid, string.Join('\n', errors) + report);
        Assert.Empty(errors);
    }

    private static byte[] Rewritten(byte[] pdf, string[]? arguments)
    {
        if (arguments is null)
        {
            return pdf;
        }

        var input = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".pdf");
        var output = input + ".out.pdf";
        File.WriteAllBytes(input, pdf);
        try
        {
            var (exit, standard, error) = ValidatorToolchain.Run(PdfValidators.Tool("qpdf"), [.. arguments, input, output]);
            Assert.True(exit == 0, standard + error);
            return File.ReadAllBytes(output);
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }
}
