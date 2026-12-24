using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Tests;
using SmartPdf.Tests.Conformance;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class ConformanceProfileTests
{
    private const ConformanceProfile Both = ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1;

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R1")]
    [Spec("CNF-001/R2")]
    public void PdfA2bDocument_PassesVeraPdfAndQpdf()
    {
        var pdf = Render(SampleReport.Create(), ConformanceProfile.PdfA2b);

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R3")]
    [Spec("CNF-001/R4")]
    public void PdfUA1Document_PassesVeraPdfAndQpdf()
    {
        var pdf = Render(SampleReport.Create(), ConformanceProfile.PdfUA1);

        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R1")]
    [Spec("CNF-001/R2")]
    [Spec("CNF-001/R3")]
    [Spec("CNF-001/R4")]
    public void CombinedDocument_PassesBothProfilesAndQpdf()
    {
        var pdf = Render(SampleReport.Create(), Both);

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R4")]
    [Spec("CNF-001/R5")]
    public void TaggedFigureOnASecondPage_PassesBothProfiles()
    {
        var document = SampleReport.Create();
        var page = document.AddPage(595, 842);
        var paragraph = document.Structure.Add(StructureRole.P);
        page.BeginElement(paragraph);
        SampleReport.Show(page, "Zweite Seite", TestFonts.NotoSans, 12, 760);
        page.End();
        page.BeginElement(document.Structure.Add(StructureRole.Figure, "Umsatz je Quartal"));
        page.FillRectangle(56, 600, 200, 80);
        page.End();

        var pdf = Render(document, Both);

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
    }

    [ValidatorFact("pdftotext")]
    [Spec("CNF-001/R4")]
    public void CombinedDocument_RoundTripsItsTextExactly() => PdfValidators.WithFile(Render(SampleReport.Create(), Both), static path =>
    {
        var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", path, "-");

        Assert.True(exitCode == 0, error);
        Assert.Empty(error);
        Assert.Equal(
            [SampleReport.Heading, SampleReport.Paragraph, SampleReport.SharedGlyph, SampleReport.Unicode, SampleReport.Footer],
            output.Split(['\n', '\f'], StringSplitOptions.RemoveEmptyEntries));
    });

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R3")]
    [Spec("CNF-001/R6")]
    public void MissingTitle_FailsVeraPdfAndPreflight() =>
        AssertNegative(static d => d.Title = null, "SPDF-UA-001", "ua1", "7.1/9", "7.1/10");

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R3")]
    [Spec("CNF-001/R6")]
    public void MissingLanguage_FailsVeraPdfAndPreflight() =>
        // Natural language cannot be determined for /ActualText (30), XMP metadata (33) or page content (34).
        AssertNegative(static d => d.Language = null, "SPDF-UA-002", "ua1", "7.2/30", "7.2/33", "7.2/34");

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R4")]
    [Spec("CNF-001/R6")]
    public void UnmarkedContent_FailsVeraPdfAndPreflight() =>
        AssertNegative(static d => d.Pages[0].FillRectangle(0, 0, 10, 10), "SPDF-UA-003", "ua1", "7.1/3");

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    public void FigureWithoutAlternativeText_FailsVeraPdfAndPreflight() => AssertNegative(
        static d =>
        {
            d.Pages[0].BeginElement(d.Structure.Add(StructureRole.Figure));
            d.Pages[0].FillRectangle(56, 600, 100, 40);
            d.Pages[0].End();
        },
        "SPDF-UA-004",
        "ua1",
        "7.3/1");

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    public void MissingGlyph_FailsBothProfilesAndPreflight()
    {
        static void Break(DocumentBuilder document)
        {
            document.Pages[0].BeginElement(document.Structure.Add(StructureRole.P));
            SampleReport.Show(document.Pages[0], "中", TestFonts.NotoSans, 12, 100);
            document.Pages[0].End();
        }

        AssertNegative(Break, "SPDF-FNT-001", "2b", "6.2.11.8/1");
        AssertNegative(Break, "SPDF-FNT-001", "ua1", "7.21.8/1");
    }

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    public void InvalidLanguageTag_FailsVeraPdfAndPreflight() =>
        AssertNegative(static d => d.Language = "german language", "SPDF-UA-006", "ua1", "7.2/29");

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    public void SkippedHeadingLevel_FailsVeraPdfAndPreflight() => AssertNegative(
        static d =>
        {
            d.Pages[0].BeginElement(d.Structure.Add(StructureRole.H3));
            SampleReport.Show(d.Pages[0], "Details", TestFonts.NotoSans, 12, 100);
            d.Pages[0].End();
        },
        "SPDF-UA-005",
        "ua1",
        "7.4.2/1");

    [ValidatorFact("verapdf")]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    public void ByteOrderMarkInText_FailsVeraPdfAndPreflight() => AssertNegative(
        static d =>
        {
            d.Pages[0].BeginElement(d.Structure.Add(StructureRole.P));
            SampleReport.Show(d.Pages[0], "a\uFEFFb", TestFonts.NotoSans, 12, 100);
            d.Pages[0].End();
        },
        "SPDF-UA-007",
        "ua1",
        "7.21.7/2");

    private static void AssertNegative(Action<DocumentBuilder> breakIt, string code, string flavour, params string[] clauses)
    {
        var document = SampleReport.Create();
        breakIt(document);

        var checkedResult = ConformanceRenderer.Render(document, Both);
        Assert.Equal(code, Assert.Single(checkedResult.Diagnostics).Code);
        Assert.Null(checkedResult.Pdf);

        var bypassed = ConformanceRenderer.Render(document, Both, preflight: false);
        Assert.Equal(clauses.Order(StringComparer.Ordinal), VeraPdf.Failures(bypassed.Pdf!, flavour).Order(StringComparer.Ordinal));
    }

    private static CosRevision Render(DocumentBuilder document, ConformanceProfile profile)
    {
        var result = ConformanceRenderer.Render(document, profile);
        Assert.Empty(result.Diagnostics);
        return result.Pdf!;
    }
}
