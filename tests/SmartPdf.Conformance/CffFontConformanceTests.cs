using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using SmartPdf.Tests;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class CffFontConformanceTests
{
    private const string Sentence = "Hello, SmartPdf! Café — 1,440.00 €";
    private const string Scripts = "Zürich, Łódź · Αθήνα · Москва";

    private static TrueTypeFont Serif { get; } = TestFonts.Parse(TestFonts.Bytes("LibertinusSerif-Regular.otf"));

    private static CosRevision Document() => TextDocument.Create((Serif, Sentence), (Serif, Scripts), (TestFonts.NotoSans, Sentence));

    [ValidatorFact("qpdf")]
    [Spec("FNT-002/R3")]
    [Spec("FNT-002/R4")]
    public void CffDocument_PassesQpdfCheck() => PdfValidators.AssertQpdfClean(Document());

    [ValidatorFact("pdftotext")]
    [Spec("FNT-002/R4")]
    public void Pdftotext_RoundTripsEveryLineExactly() => AssertText(Document(), Sentence, Scripts, Sentence);

    /// <summary>Ligatures map one glyph back to several characters.</summary>
    [ValidatorFact("pdftotext")]
    [Spec("FNT-002/R4")]
    public void Pdftotext_RoundTripsLigatures()
    {
        const string Text = "office waffle shuffle, AVATAR To";

        AssertText(Page(new OpenTypeTextShaper().Shape(Text, Serif), 14), Text);
    }

    /// <summary>The document is not PDF/A, so only the font clauses of ISO 19005-2 §6.2.11 are asserted.</summary>
    [ValidatorFact("verapdf")]
    [Spec("FNT-002/R3")]
    [Spec("FNT-002/R4")]
    public void VeraPdf_ReportsNoFontViolations()
    {
        foreach (var revision in (CosRevision[])[Document(), Rectangles(cidKeyed: false), Rectangles(cidKeyed: true)])
        {
            var failures = VeraPdf.Failures(revision, "2u");

            Assert.DoesNotContain(failures, static rule => rule.StartsWith("6.2.11", StringComparison.Ordinal));
        }
    }

    [ValidatorFact("mutool")]
    [Spec("FNT-002/R4")]
    public void MuPdf_DrawsTheSubsettedOutlines()
    {
        var page = MuPdf.Render(Page(new BasicTextShaper().Shape("I", Serif), 100));

        // The stem of a serif capital I, somewhere along a line through its middle.
        var ink = Enumerable.Range(100, 40).Count(x => page.At(x, 430).Red < 128);
        Assert.InRange(ink, 5, 20);
    }

    /// <summary>
    /// The CID-keyed source gives glyphs CIDs that differ from their glyph IDs, and <c>A</c> and <c>B</c> swap
    /// CIDs. Drawing the right rectangle proves that the embedded charset selects the right glyph.
    /// </summary>
    [ValidatorFact("mutool")]
    [Spec("FNT-002/R3")]
    [Spec("FNT-002/R4")]
    public void MuPdf_DrawsTheRequestedGlyphOfNameKeyedAndCidKeyedFonts()
    {
        foreach (var cidKeyed in (bool[])[false, true])
        {
            var page = MuPdf.Render(Rectangles(cidKeyed));

            // "AB" at 100 pt from x = 100: A covers 105..125 through a local subroutine, B covers 180..200 through a global one.
            Assert.Equal((0, 0, 0), page.At(115, 430));
            Assert.Equal((255, 255, 255), page.At(140, 430));
            Assert.Equal((255, 255, 255), page.At(165, 430));
            Assert.Equal((0, 0, 0), page.At(190, 430));
        }
    }

    private static CosRevision Rectangles(bool cidKeyed) =>
        Page(new BasicTextShaper().Shape("AB", TestFonts.Parse(SyntheticCff.Font(cidKeyed))), 100);

    private static void AssertText(CosRevision revision, params string[] lines) => PdfValidators.WithFile(revision, path =>
    {
        var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", path, "-");

        Assert.True(exitCode == 0, error);
        Assert.Empty(error);
        Assert.Equal(lines, output.Split(['\n', '\f'], StringSplitOptions.RemoveEmptyEntries));
    });

    // One A4 page with the run at (100, 400).
    private static CosRevision Page(GlyphRun run, double fontSize)
    {
        var writer = new CosWriter();
        var catalog = writer.Reserve();
        var pages = writer.Reserve();
        var page = writer.Reserve();
        var fontReference = writer.Reserve();
        var font = new EmbeddedFont(run.Font);

        var content = new ContentStreamBuilder();
        content.ShowGlyphRun(run, font, "F1", fontSize, 100, 400);
        font.WriteTo(writer, fontReference);
        var contents = writer.WriteObject(content.ToStream());
        writer.WriteObject(page, new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = pages,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(595), new CosInteger(842) },
            ["Resources"] = new CosDictionary { ["Font"] = new CosDictionary { ["F1"] = fontReference } },
            ["Contents"] = contents,
        });
        writer.WriteObject(pages, new CosDictionary
        {
            ["Type"] = new CosName("Pages"),
            ["Kids"] = new CosArray { page },
            ["Count"] = new CosInteger(1),
        });
        writer.WriteObject(catalog, new CosDictionary { ["Type"] = new CosName("Catalog"), ["Pages"] = pages });

        return writer.Finish(new CosDictionary { ["Root"] = catalog });
    }
}
