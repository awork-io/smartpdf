using System.Text;
using System.Xml.Linq;
using SmartPdf.Core.Cos;
using SmartPdf.Tests;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Fonts;
using UglyToad.PdfPig;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class FontConformanceTests
{
    private const string Sentence = "Hello, SmartPdf! Café — 1,440.00 €";
    private const string NonBmp = "Mono \U0001D670\U0001D671\U0001D672 \U0001D55A Zürich";

    // U+002F and U+2215 share one glyph in Noto Sans, so /ToUnicode alone cannot keep them apart.
    private const string SharedGlyph = "Ratio 1/2 and 1\u22152";

    private static CosRevision Document() => TextDocument.Create(
        (TestFonts.NotoSans, Sentence),
        (TestFonts.DejaVuSansMono, NonBmp),
        (TestFonts.NotoSans, SharedGlyph));

    [ValidatorFact("qpdf")]
    [Spec("FNT-001/R3")]
    [Spec("FNT-001/R4")]
    public void TextDocument_PassesQpdfCheck() => PdfValidators.AssertQpdfClean(Document());

    [ValidatorFact("pdftotext")]
    [Spec("FNT-001/R5")]
    public void Pdftotext_RoundTripsEveryLineExactly() => PdfValidators.WithFile(Document(), static path =>
    {
        var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", path, "-");

        Assert.True(exitCode == 0, error);
        Assert.Empty(error);
        Assert.Equal([Sentence, NonBmp, SharedGlyph], output.Split(['\n', '\f'], StringSplitOptions.RemoveEmptyEntries));
    });

    [Fact]
    [Spec("FNT-001/R3")]
    [Spec("FNT-001/R5")]
    public void PdfPig_ExtractsTheExactText()
    {
        // PdfPig does not apply /ActualText, so this document has no shared glyphs.
        var revision = TextDocument.Create((TestFonts.NotoSans, Sentence), (TestFonts.DejaVuSansMono, NonBmp));

        using var document = PdfDocument.Open(revision.Bytes.ToArray(), new ParsingOptions { UseLenientParsing = false });

        var text = new StringBuilder();
        foreach (var letter in document.GetPage(1).Letters)
        {
            text.Append(letter.Value);
        }

        Assert.Equal(Sentence + NonBmp, text.ToString());
    }

    /// <summary>
    /// The document is not PDF/A yet (CNF-001), so only the font clauses of ISO 19005-2 §6.2.11 are asserted:
    /// embedding, CIDToGIDMap, width consistency and, at level U, the ToUnicode mapping.
    /// </summary>
    [ValidatorFact("verapdf")]
    [Spec("FNT-001/R3")]
    [Spec("FNT-001/R4")]
    [Spec("FNT-001/R5")]
    public void VeraPdf_ReportsNoFontViolations() => PdfValidators.WithFile(Document(), static path =>
    {
        var (_, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("verapdf"), "--flavour", "2u", "--format", "mrr", path);

        var report = XDocument.Parse(output);
        var failed = report.Descendants("rule")
            .Where(static rule => (string?)rule.Attribute("status") == "failed")
            .Select(static rule => (string)rule.Attribute("clause")!)
            .ToArray();

        // Missing XMP metadata must fail; otherwise the validator did not actually check the file.
        Assert.True(failed.Length > 0, "No validation result: " + output + error);
        Assert.DoesNotContain(failed, static clause => clause.StartsWith("6.2.11", StringComparison.Ordinal));
    });
}
