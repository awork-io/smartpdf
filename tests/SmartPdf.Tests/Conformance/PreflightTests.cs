using System.Buffers.Binary;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Conformance;

public sealed class PreflightTests
{
    private const ConformanceProfile Both = ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1;

    [Theory]
    [Spec("CNF-001/R5")]
    [InlineData(ConformanceProfile.None)]
    [InlineData(ConformanceProfile.PdfA2b)]
    [InlineData(ConformanceProfile.PdfUA1)]
    [InlineData(Both)]
    public void CompliantDocument_HasNoDiagnostics(ConformanceProfile profile)
    {
        var result = ConformanceRenderer.Render(SampleReport.Create(), profile);

        Assert.Empty(result.Diagnostics);
        Assert.NotNull(result.Pdf);
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    [InlineData(null)]
    [InlineData("  ")]
    public void MissingTitle_IsAPdfUaError(string? title)
    {
        var document = SampleReport.Create();
        document.Title = title;

        AssertSingle(document, ConformanceProfile.PdfUA1, "SPDF-UA-001", "/title");
        Assert.Empty(ConformanceRenderer.Render(document, ConformanceProfile.PdfA2b).Diagnostics);
    }

    [Fact]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    public void MissingLanguage_IsAPdfUaError()
    {
        var document = SampleReport.Create();
        document.Language = null;

        AssertSingle(document, ConformanceProfile.PdfUA1, "SPDF-UA-002", "/language");
        Assert.Empty(ConformanceRenderer.Render(document, ConformanceProfile.PdfA2b).Diagnostics);
    }

    [Fact]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    public void UnmarkedContent_IsAPdfUaError()
    {
        var document = SampleReport.Create();
        var index = document.Pages[0].Painted.Count;
        document.Pages[0].FillRectangle(0, 0, 10, 10);

        AssertSingle(document, ConformanceProfile.PdfUA1, "SPDF-UA-003", $"/pages/0/content/{index}");
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    [InlineData(null)]
    [InlineData("")]
    public void FigureWithoutAlternativeText_IsAPdfUaError(string? alternativeText)
    {
        var document = SampleReport.Create();
        document.Structure.Add(StructureRole.P).Add(StructureRole.Figure, alternativeText);

        AssertSingle(document, ConformanceProfile.PdfUA1, "SPDF-UA-004", "/structure/2/0");
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [Spec("CNF-001/R6")]
    [InlineData(ConformanceProfile.PdfA2b)]
    [InlineData(ConformanceProfile.PdfUA1)]
    public void MissingGlyph_IsAnErrorThatNamesTheCharacters(ConformanceProfile profile)
    {
        var document = SampleReport.Create();
        var index = document.Pages[0].Painted.Count;
        document.Pages[0].BeginElement(document.Structure.Add(StructureRole.P));
        SampleReport.Show(document.Pages[0], "a中b\U00020000", TestFonts.NotoSans, 12, 100);
        document.Pages[0].End();

        var diagnostic = AssertSingle(document, profile, "SPDF-FNT-001", $"/pages/0/content/{index}");

        Assert.Contains("U+4E2D, U+20000", diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [InlineData("german language")]
    [InlineData("de_DE")]
    [InlineData("toolongsubtag")]
    public void InvalidLanguageTag_IsAPdfUaError(string language)
    {
        var document = SampleReport.Create();
        document.Language = language;

        AssertSingle(document, ConformanceProfile.PdfUA1, "SPDF-UA-006", "/language");
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [InlineData(new[] { StructureRole.H3 }, "/structure/2")] // H1 -> H3
    [InlineData(new[] { StructureRole.H2, StructureRole.H1, StructureRole.H3 }, "/structure/4")]
    public void SkippedHeadingLevel_IsAPdfUaError(object headings, string path)
    {
        var document = SampleReport.Create();
        foreach (var heading in (StructureRole[])headings)
        {
            document.Structure.Add(heading);
        }

        AssertSingle(document, ConformanceProfile.PdfUA1, "SPDF-UA-005", path);
    }

    [Fact]
    [Spec("CNF-001/R5")]
    public void FirstHeading_MustBeLevelOne()
    {
        var document = new DocumentBuilder { Title = "t", Language = "en" };
        document.Structure.Add(StructureRole.P).Add(StructureRole.H2);

        AssertSingle(document, ConformanceProfile.PdfUA1, "SPDF-UA-005", "/structure/0/0");
    }

    [Fact]
    [Spec("CNF-001/R5")]
    public void HeadingLevels_MayRepeatAndReturnToAnyHigherLevel()
    {
        var document = SampleReport.Create();
        foreach (var role in new[] { "H2", "H3", "H3", "H1", "H2" })
        {
            document.Structure.Add(Enum.Parse<StructureRole>(role));
        }

        Assert.Empty(ConformanceRenderer.Render(document, ConformanceProfile.PdfUA1).Diagnostics);
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [InlineData("a\uFEFFb", "U+FEFF")]
    [InlineData("a\uFFFEb", "U+FFFE")]
    public void CharactersPdfUaCannotMap_AreReported(string text, string codePoint)
    {
        var document = SampleReport.Create();
        var index = document.Pages[0].Painted.Count;
        document.Pages[0].BeginElement(document.Structure.Add(StructureRole.P));
        SampleReport.Show(document.Pages[0], text, TestFonts.NotoSans, 12, 100);
        document.Pages[0].End();

        var diagnostics = ConformanceRenderer.Render(document, ConformanceProfile.PdfUA1).Diagnostics;

        // A font without the character also reports it as a missing glyph.
        var diagnostic = Assert.Single(diagnostics, static d => d.Code == "SPDF-UA-007");
        Assert.Equal($"/pages/0/content/{index}", diagnostic.Path);
        Assert.Contains(codePoint, diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-001/R5")]
    public void RestrictedFontLicense_IsReportedOnceAtItsFirstUse()
    {
        var synthetic = new SyntheticFont();
        synthetic.Glyphs.Add(SyntheticFont.SimpleGlyph(0, 0, 10, 10));
        var os2 = new byte[78];
        BinaryPrimitives.WriteUInt16BigEndian(os2.AsSpan(8), 2);
        synthetic.Extra["OS/2"] = os2;
        var font = TestFonts.Parse(synthetic.Build());
        var document = new DocumentBuilder { Title = "t", Language = "en" };
        var page = document.AddPage(100, 100);
        page.BeginArtifact();
        SampleReport.Show(page, "A", font, 12, 50);
        SampleReport.Show(page, "A", font, 12, 20);
        page.End();

        AssertSingle(document, Both, "SPDF-FNT-002", "/pages/0/content/0");
        Assert.Empty(ConformanceRenderer.Render(document, ConformanceProfile.None).Diagnostics);
    }

    [Fact]
    [Spec("CNF-001/R5")]
    public void Encryption_IsForbiddenByPdfAAndPdfUA1()
    {
        var document = SampleReport.Create();
        document.Encryption = new PdfEncryption { Seed = new byte[32] };

        foreach (var profile in (ConformanceProfile[])[ConformanceProfile.PdfA2b, ConformanceProfile.PdfA3b, ConformanceProfile.PdfA4])
        {
            AssertSingle(document, profile, "SPDF-A-001", "/encryption");
        }

        AssertSingle(document, ConformanceProfile.PdfUA1, "SPDF-SEC-001", "/encryption");
        Assert.Equal(["SPDF-A-001", "SPDF-SEC-001"], Preflight.Check(document, Both).Select(static d => d.Code));
        Assert.Empty(Preflight.Check(document, ConformanceProfile.None));
        Assert.Empty(Preflight.Check(document, ConformanceProfile.PdfUA2));
    }

    [Fact]
    [Spec("CNF-001/R5")]
    public void SeveralProblems_AreReportedInAStableOrder()
    {
        var document = SampleReport.Create();
        document.Title = null;
        document.Language = null;
        document.Pages[0].FillRectangle(0, 0, 10, 10);

        var codes = ConformanceRenderer.Render(document, Both).Diagnostics.Select(static d => d.Code);

        Assert.Equal(["SPDF-UA-001", "SPDF-UA-002", "SPDF-UA-003"], codes);
    }

    [Fact]
    [Spec("CNF-001/R6")]
    public void BypassingPreflight_ProducesTheNonCompliantDocument()
    {
        var document = SampleReport.Create();
        document.Title = null;

        var result = ConformanceRenderer.Render(document, Both, preflight: false);

        Assert.Empty(result.Diagnostics);
        Assert.NotNull(result.Pdf);
    }

    private static Diagnostic AssertSingle(DocumentBuilder document, ConformanceProfile profile, string code, string path)
    {
        var result = ConformanceRenderer.Render(document, profile);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal((code, path, DiagnosticSeverity.Error), (diagnostic.Code, diagnostic.Path, diagnostic.Severity));
        Assert.Equal("CNF-001/R5", diagnostic.RequirementId);
        Assert.False(string.IsNullOrWhiteSpace(diagnostic.Message));
        Assert.False(string.IsNullOrWhiteSpace(diagnostic.FixHint));
        Assert.Null(result.Pdf);
        return diagnostic;
    }
}
