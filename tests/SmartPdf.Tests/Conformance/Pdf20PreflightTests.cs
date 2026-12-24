using SmartPdf.Core.Conformance;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Conformance;

public sealed class Pdf20PreflightTests
{
    private const ConformanceProfile A4UA2 = ConformanceProfile.PdfA4 | ConformanceProfile.PdfUA2;

    [Theory]
    [Spec("CNF-002/R5")]
    [InlineData(ConformanceProfile.PdfA3b)]
    [InlineData(ConformanceProfile.PdfA4)]
    [InlineData(ConformanceProfile.PdfUA2)]
    [InlineData(A4UA2)]
    [InlineData(ConformanceProfile.PdfA3b | ConformanceProfile.PdfUA1)]
    [InlineData(ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1)]
    public void SupportedProfiles_HaveNoDiagnostics(ConformanceProfile profile)
    {
        var result = ConformanceRenderer.Render(SampleReport.Create(), profile);

        Assert.Empty(result.Diagnostics);
        Assert.NotNull(result.Pdf);
    }

    [Theory]
    [Spec("CNF-002/R5")]
    [InlineData(ConformanceProfile.PdfA2b | ConformanceProfile.PdfA3b)]
    [InlineData(ConformanceProfile.PdfA2b | ConformanceProfile.PdfA4)]
    [InlineData(ConformanceProfile.PdfA3b | ConformanceProfile.PdfA4)]
    [InlineData(ConformanceProfile.PdfUA1 | ConformanceProfile.PdfUA2)]
    [InlineData(ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA2)]
    [InlineData(ConformanceProfile.PdfA3b | ConformanceProfile.PdfUA2)]
    [InlineData(ConformanceProfile.PdfA4 | ConformanceProfile.PdfUA1)]
    public void IncompatibleProfiles_AreRejected(ConformanceProfile profile) =>
        AssertSingle(SampleReport.Create(), profile, "SPDF-CNF-001", "/conformance");

    [Theory]
    [Spec("CNF-002/R5")]
    [InlineData(ConformanceProfile.PdfA2b)]
    [InlineData(ConformanceProfile.PdfA4)]
    [InlineData(A4UA2)]
    public void Attachments_AreRejectedWhereOnlyPdfAFilesAreAllowed(ConformanceProfile profile)
    {
        var document = WithAttachment(File("a.xml"));

        AssertSingle(document, profile, "SPDF-ATT-004", "/attachments/0");
    }

    [Theory]
    [Spec("CNF-002/R5")]
    [InlineData(ConformanceProfile.None)]
    [InlineData(ConformanceProfile.PdfA3b)]
    [InlineData(ConformanceProfile.PdfUA1)]
    [InlineData(ConformanceProfile.PdfUA2)]
    public void Attachments_AreAllowedInTheOtherProfiles(ConformanceProfile profile)
    {
        var result = ConformanceRenderer.Render(WithAttachment(File("a.xml")), profile);

        Assert.Empty(result.Diagnostics);
        Assert.NotNull(result.Pdf);
    }

    [Theory]
    [Spec("CNF-002/R5")]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("dir/a.xml")]
    [InlineData("dir\\a.xml")]
    [InlineData("a\n.xml")]
    public void UnusableNames_AreRejected(string name) =>
        AssertSingle(WithAttachment(File(name)), ConformanceProfile.None, "SPDF-ATT-001", "/attachments/0/name");

    [Fact]
    [Spec("CNF-002/R5")]
    public void NamesUsedTwice_AreRejected() => AssertSingle(
        WithAttachment(File("a.xml"), File("a.xml")), ConformanceProfile.PdfA3b, "SPDF-ATT-001", "/attachments/1/name");

    [Theory]
    [Spec("CNF-002/R5")]
    [InlineData("")]
    [InlineData("xml")]
    [InlineData("text/")]
    [InlineData("text/xml; charset=utf-8")]
    [InlineData("text/x/y")]
    [InlineData("text/xml\n")]
    public void InvalidMimeTypes_AreRejected(string mimeType) => AssertSingle(
        WithAttachment(File("a.xml") with { MimeType = mimeType }), ConformanceProfile.PdfA3b, "SPDF-ATT-002", "/attachments/0/mimeType");

    [Fact]
    [Spec("CNF-002/R5")]
    public void MissingResources_AreRejectedInEveryProfile()
    {
        var document = WithAttachment(File("a.xml") with { Data = null, DataError = "The resource 'xml' is missing." });

        var diagnostic = AssertSingle(document, ConformanceProfile.None, "SPDF-ATT-003", "/attachments/0/resourceName");
        Assert.Equal("The resource 'xml' is missing.", diagnostic.Message);
    }

    [Fact]
    [Spec("CNF-002/R5")]
    public void UnknownRelationships_AreRejected() => AssertSingle(
        WithAttachment(File("a.xml") with { Relationship = "7" }), ConformanceProfile.None, "SPDF-ATT-006", "/attachments/0/relationship");

    [Fact]
    [Spec("CNF-002/R5")]
    public void PdfUA2_RequiresAnAttachmentDescription()
    {
        var document = WithAttachment(File("a.xml") with { Description = null });

        AssertSingle(document, ConformanceProfile.PdfUA2, "SPDF-ATT-005", "/attachments/0/description");
        Assert.Empty(ConformanceRenderer.Render(document, ConformanceProfile.PdfA3b | ConformanceProfile.PdfUA1).Diagnostics);
    }

    [Fact]
    [Spec("CNF-002/R5")]
    public void PdfUA2_AppliesTheAccessibilityChecks()
    {
        var document = SampleReport.Create();
        document.Title = null;
        document.Language = null;
        document.Pages[0].FillRectangle(0, 0, 10, 10);

        var codes = ConformanceRenderer.Render(document, ConformanceProfile.PdfUA2).Diagnostics.Select(static d => d.Code);

        Assert.Equal(["SPDF-UA-001", "SPDF-UA-002", "SPDF-UA-003"], codes);
    }

    [Fact]
    [Spec("CNF-002/R5")]
    public void SkippedHeadingLevels_AreAnErrorInPdfUA1Only()
    {
        var document = SampleReport.Create();
        var page = document.Pages[0];
        page.BeginElement(document.Structure.Add(StructureRole.H3));
        SampleReport.Show(page, "Details", TestFonts.NotoSans, 12, 100);
        page.End();

        Assert.Equal("SPDF-UA-005", Assert.Single(ConformanceRenderer.Render(document, ConformanceProfile.PdfUA1).Diagnostics).Code);
        Assert.Empty(ConformanceRenderer.Render(document, ConformanceProfile.PdfUA2).Diagnostics);
    }

    [Theory]
    [Spec("CNF-002/R5")]
    [InlineData("\uE000")]
    [InlineData("\U000F0000")]
    [InlineData("\U0010FFFD")]
    public void PdfUA2_RejectsPrivateUseCharactersInAlternativeText(string character)
    {
        var document = SampleReport.Create();
        document.Pages[0].BeginElement(document.Structure.Add(StructureRole.Figure, "icon " + character));
        document.Pages[0].FillRectangle(56, 600, 10, 10);
        document.Pages[0].End();

        Assert.Equal("SPDF-UA-008", Assert.Single(ConformanceRenderer.Render(document, ConformanceProfile.PdfUA2).Diagnostics).Code);
        Assert.Empty(ConformanceRenderer.Render(document, ConformanceProfile.PdfUA1).Diagnostics);
    }

    [Fact]
    [Spec("CNF-002/R5")]
    public void PdfUA2_RejectsPrivateUseCharactersInLinkDescriptions()
    {
        var document = SampleReport.Create();
        var page = document.Pages[0];
        var element = document.Structure.Add(StructureRole.P).Add(StructureRole.Link);
        page.BeginElement(element);
        SampleReport.Show(page, "Site", TestFonts.NotoSans, 12, 100);
        page.End();
        page.AddLink(new LinkAnnotation(56, 100, 30, 12, "https://example.com", "Site \uE000", element));

        var diagnostic = AssertSingle(document, ConformanceProfile.PdfUA2, "SPDF-UA-008", "/structure/2/0");
        Assert.Contains("U+E000", diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("CNF-002/R5")]
    [InlineData("a\uE000.xml", "Data", "/attachments/0/name")]
    [InlineData("a.xml", "Data \uE000", "/attachments/0/description")]
    public void PdfUA2_RejectsPrivateUseCharactersInAttachmentTexts(string name, string description, string path) => AssertSingle(
        WithAttachment(File(name) with { Description = description }), ConformanceProfile.PdfUA2, "SPDF-UA-008", path);

    [Theory]
    [Spec("CNF-002/R5")]
    [InlineData(ConformanceProfile.PdfA3b)]
    [InlineData(ConformanceProfile.PdfA4)]
    public void TheFontRulesOfPdfA_ApplyToTheNewProfiles(ConformanceProfile profile)
    {
        var document = SampleReport.Create();
        document.Pages[0].BeginElement(document.Structure.Add(StructureRole.P));
        SampleReport.Show(document.Pages[0], "中", TestFonts.NotoSans, 12, 100);
        document.Pages[0].End();

        Assert.Equal("SPDF-FNT-001", Assert.Single(ConformanceRenderer.Render(document, profile).Diagnostics).Code);
    }

    private static EmbeddedFile File(string name) => new(name, "text/xml", "Data", new byte[] { 1 }) { Description = "Data" };

    private static DocumentBuilder WithAttachment(params EmbeddedFile[] files)
    {
        var document = SampleReport.Create();
        document.Attachments.AddRange(files);
        return document;
    }

    private static Diagnostic AssertSingle(DocumentBuilder document, ConformanceProfile profile, string code, string path)
    {
        var result = ConformanceRenderer.Render(document, profile);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal((code, path, DiagnosticSeverity.Error), (diagnostic.Code, diagnostic.Path, diagnostic.Severity));
        Assert.Equal("CNF-002/R5", diagnostic.RequirementId);
        Assert.False(string.IsNullOrWhiteSpace(diagnostic.Message));
        Assert.False(string.IsNullOrWhiteSpace(diagnostic.FixHint));
        Assert.Null(result.Pdf);
        return diagnostic;
    }
}
