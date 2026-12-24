using System.Text.RegularExpressions;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Content;

public sealed partial class EmbeddedFontTests
{
    [Fact]
    [Spec("FNT-001/R3")]
    public void Font_IsType0WithIdentityEncodedTrueTypeDescendant()
    {
        var revision = Write(TestFonts.NotoSans, (43, "H"));

        var type0 = PdfObjects.Dictionary(revision, 1);
        Assert.Matches(@"^<< /Type /Font /Subtype /Type0 /BaseFont /[A-Z]{6}\+NotoSans-Regular /Encoding /Identity-H /DescendantFonts \[\d+ 0 R\] /ToUnicode \d+ 0 R >>$", type0);
        var cid = PdfObjects.Dictionary(revision, PdfObjects.Reference(type0, "DescendantFonts"));
        Assert.Contains("/Type /Font /Subtype /CIDFontType2 /BaseFont /", cid, StringComparison.Ordinal);
        Assert.Contains("/CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >>", cid, StringComparison.Ordinal);
        Assert.Contains("/CIDToGIDMap /Identity", cid, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("FNT-001/R3")]
    public void Widths_AreGroupedByConsecutiveGlyphsAndScaledTo1000Units()
    {
        var noto = Write(TestFonts.NotoSans, (538, "€"), (43, "H"), (44, "I"));
        var mono = Write(TestFonts.DejaVuSansMono, (36, "A"));

        var expected = $"/W [43 [741 {TestFonts.NotoSans.GetAdvanceWidth(44)}] 538 [572]]";
        Assert.Contains(expected, Descendant(noto), StringComparison.Ordinal);
        Assert.Contains("/W [36 [602.0508]]", Descendant(mono), StringComparison.Ordinal); // 1233 * 1000 / 2048
    }

    [Fact]
    [Spec("FNT-001/R3")]
    public void Descriptor_CarriesScaledMetricsAndFlags()
    {
        var noto = Write(TestFonts.NotoSans, (43, "H"));
        var mono = Write(TestFonts.DejaVuSansMono, (36, "A"));

        var descriptor = PdfObjects.Dictionary(noto, PdfObjects.Reference(Descendant(noto), "FontDescriptor"));
        Assert.Matches(
            @"^<< /Type /FontDescriptor /FontName /[A-Z]{6}\+NotoSans-Regular /Flags 4 /FontBBox \[-621 -394 2800 1347\] /ItalicAngle 0 /Ascent 1069 /Descent -293 /CapHeight 714 /StemV 95 /FontFile2 \d+ 0 R >>$",
            descriptor);
        var monoDescriptor = PdfObjects.Dictionary(mono, PdfObjects.Reference(Descendant(mono), "FontDescriptor"));
        Assert.Contains("/Flags 5 ", monoDescriptor, StringComparison.Ordinal);
        Assert.Contains("/Ascent 928.2227 /Descent -235.8398 ", monoDescriptor, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("FNT-001/R3")]
    public void FontFile_IsTheFlateCompressedSubsetWithItsUncompressedLength()
    {
        var revision = Write(TestFonts.NotoSans, (43, "H"), (171, "é"));
        var descriptor = PdfObjects.Dictionary(revision, PdfObjects.Reference(Descendant(revision), "FontDescriptor"));
        var file = PdfObjects.Reference(descriptor, "FontFile2");

        var data = PdfObjects.Stream(revision, file);

        Assert.Matches($@"^<< /Length1 {data.Length} /Filter /FlateDecode /Length \d+ >>$", PdfObjects.Dictionary(revision, file));
        Assert.Equal(TrueTypeSubsetter.Subset(TestFonts.NotoSans, [43, 171]), data);
    }

    [Fact]
    [Spec("FNT-001/R3")]
    public void SubsetTag_DependsOnlyOnTheSubset()
    {
        var first = BaseFont(Write(TestFonts.NotoSans, (43, "H")));

        Assert.Equal(first, BaseFont(Write(TestFonts.NotoSans, (43, "H"))));
        Assert.NotEqual(first, BaseFont(Write(TestFonts.NotoSans, (44, "I"))));
    }

    [Theory]
    [Spec("FNT-001/R3")]
    [InlineData("My\0 Font(1)/x", "+MyFont1x")]
    [InlineData("中", "+Font")]
    [InlineData("", "+Font")]
    public void BaseFont_KeepsOnlyCharactersAllowedInPostScriptNames(string name, string expectedSuffix)
    {
        var synthetic = new SyntheticFont();
        synthetic.Extra["name"] = SyntheticFont.NameTable(name, "Family");

        var baseFont = BaseFont(Write(TestFonts.Parse(synthetic.Build())));

        Assert.EndsWith(expectedSuffix, baseFont, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("FNT-001/R5")]
    public void FirstTextClaimsAGlyphAndLaterDifferentTextIsRejected()
    {
        var font = new EmbeddedFont(TestFonts.NotoSans);

        Assert.True(font.TryMap(18, "/"));
        Assert.True(font.TryMap(18, "/"));
        Assert.False(font.TryMap(18, "\u2215"));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.TryMap(60000, "x"));
    }

    [Fact]
    [Spec("FNT-001/R5")]
    public void EveryUsedGlyph_HasAToUnicodeEntry()
    {
        var writer = new CosWriter();
        var reference = writer.Reserve();
        var font = new EmbeddedFont(TestFonts.NotoSans);
        font.TryMap(43, "H");
        font.Add(44); // used only inside an /ActualText span
        font.WriteTo(writer, reference);
        var revision = writer.Finish(new CosDictionary { ["Root"] = reference });

        var cmap = ToUnicodeMap.Parse(PdfObjects.Stream(revision, PdfObjects.Reference(PdfObjects.Dictionary(revision, 1), "ToUnicode")));

        Assert.Equal("H", cmap[43]);
        Assert.Equal("\uFFFD", cmap[44]);
        Assert.Equal(2, cmap.Count);
    }

    private static CosRevision Write(TrueTypeFont trueType, params (ushort GlyphId, string Text)[] glyphs)
    {
        var writer = new CosWriter();
        var reference = writer.Reserve();
        var font = new EmbeddedFont(trueType);
        foreach (var (glyphId, text) in glyphs)
        {
            font.TryMap(glyphId, text);
        }

        font.WriteTo(writer, reference);
        return writer.Finish(new CosDictionary { ["Root"] = reference });
    }

    private static string Descendant(CosRevision revision) =>
        PdfObjects.Dictionary(revision, PdfObjects.Reference(PdfObjects.Dictionary(revision, 1), "DescendantFonts"));

    private static string BaseFont(CosRevision revision) => BaseFontName().Match(PdfObjects.Dictionary(revision, 1)).Value;

    [GeneratedRegex(@"/BaseFont /\S+")]
    private static partial Regex BaseFontName();
}
