using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class DefaultFontsConformanceTests
{
    [ValidatorFact("verapdf")]
    [Spec("API-002/R4")]
    public void ZeroConfigDocument_PassesQpdfAndBothProfiles()
    {
        var result = Pdf.Render(new PdfDocument
        {
            Title = "Hello",
            Language = "en",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Sections = [new Section { Content = [new Heading(1, "Hello"), new Paragraph(["from ", new Strong("SmartPdf")])] }],
        });

        Assert.Empty(result.Diagnostics);
        var revision = new CosRevision(result.Pdf, 0, 0, [], []);
        PdfValidators.AssertQpdfClean(revision);
        Assert.Empty(VeraPdf.Failures(revision, "2b"));
        Assert.Empty(VeraPdf.Failures(revision, "ua1"));
    }
}
