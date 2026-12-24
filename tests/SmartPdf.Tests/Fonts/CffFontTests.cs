using System.Buffers.Binary;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Content;
using Xunit;

namespace SmartPdf.Tests.Fonts;

public sealed class CffFontTests
{
    private const string Libertinus = "LibertinusSerif-Regular.otf";

    private static TrueTypeFont Serif { get; } = TestFonts.Parse(TestFonts.Bytes(Libertinus));

    [Fact]
    [Spec("FNT-002/R1")]
    public void OpenTypeCff_MetricsNamesAndMappingsAreRead()
    {
        Assert.True(Serif.HasCffOutlines);
        Assert.False(TestFonts.NotoSans.HasCffOutlines);
        Assert.Equal(1000, Serif.UnitsPerEm);
        Assert.Equal(2793, Serif.GlyphCount);
        Assert.Equal((894, -246, 0), (Serif.Ascender, Serif.Descender, Serif.LineGap));
        Assert.Equal(new FontBoundingBox(-6275, -256, 6171, 1125), Serif.BoundingBox);
        Assert.Equal((658, 429, 400), (Serif.CapHeight, Serif.XHeight, Serif.WeightClass));
        Assert.False(Serif.IsRestrictedLicense);
        Assert.False(Serif.IsItalic);
        Assert.Equal("LibertinusSerif-Regular", Serif.PostScriptName);
        Assert.Equal("Libertinus Serif", Serif.FamilyName);
        Assert.Equal(41, Serif.GetGlyphId('H'));
        Assert.Equal(1845, Serif.GetGlyphId('€'));
        Assert.Equal(730, Serif.GetAdvanceWidth(41));
        Assert.Equal(465, Serif.GetAdvanceWidth(1845));
    }

    [Fact]
    [Spec("FNT-002/R1")]
    public void OpenTypeCff_LayoutTablesAndRawCffTableAreAvailable()
    {
        Assert.NotNull(Serif.LayoutTables.Gdef);
        Assert.NotNull(Serif.LayoutTables.Gsub);
        Assert.NotNull(Serif.LayoutTables.Gpos);
        Assert.True(Serif.TryGetTable("CFF ", out var table));
        Assert.Equal(new SfntInspector(TestFonts.Bytes(Libertinus)).Table("CFF "), table.Span);
    }

    [Theory]
    [Spec("FNT-002/R1")]
    [InlineData(false)]
    [InlineData(true)]
    public void SyntheticCff_IsParsed(bool cidKeyed)
    {
        var font = TestFonts.Parse(SyntheticCff.Font(cidKeyed));

        Assert.True(font.HasCffOutlines);
        Assert.Equal(4, font.GlyphCount);
        Assert.Equal(2, font.GetGlyphId('B'));
    }

    [Fact]
    [Spec("FNT-002/R1")]
    public void GlyphBounds_AreNotAvailableForCffOutlines()
    {
        Assert.Equal(default, Serif.GetGlyphBounds(41));
        Assert.Throws<ArgumentOutOfRangeException>(() => Serif.GetGlyphBounds(2793));
    }

    [Fact]
    [Spec("FNT-002/R1")]
    public void MissingCffTable_IsReported()
    {
        var font = new SyntheticFont { Version = 0x4F54544F };

        AssertRejected(font.Build(), "CFF ");
    }

    [Fact]
    [Spec("FNT-002/R1")]
    public void Cff2Outlines_AreReportedAsUnsupported()
    {
        var font = new SyntheticFont { Version = 0x4F54544F };
        font.Extra["CFF2"] = [2, 0, 5, 0, 0];

        AssertRejected(font.Build(), "CFF2");
    }

    [Fact]
    [Spec("FNT-002/R1")]
    public void UnsupportedCffVersion_IsReported()
    {
        var table = SyntheticCff.Table(cidKeyed: false);
        table[0] = 2;

        AssertRejected(SyntheticCff.Wrap(table), "version");
    }

    [Fact]
    [Spec("FNT-002/R1")]
    public void GlyphCountMismatch_IsReported()
    {
        var data = SyntheticCff.Font(cidKeyed: false);
        var maxp = new SfntInspector(data).TableOffset("maxp");
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(maxp + 4), 3);

        AssertRejected(data, "glyph");
    }

    [Theory]
    [Spec("FNT-002/R1")]
    [InlineData(false)]
    [InlineData(true)]
    public void TruncatedCffTables_NeverThrow(bool cidKeyed)
    {
        var table = SyntheticCff.Table(cidKeyed);
        for (var length = 0; length < table.Length; length++)
        {
            AssertUsableOrRejected(SyntheticCff.Wrap(table[..length]));
        }
    }

    [Fact]
    [Spec("FNT-002/R1")]
    public void TruncatedOpenTypeFonts_NeverThrow()
    {
        var data = TestFonts.Bytes(Libertinus);
        for (var length = 0; length < data.Length; length += 4999)
        {
            AssertUsableOrRejected(data[..length]);
        }
    }

    [Theory]
    [Spec("FNT-002/R1")]
    [Spec("FNT-002/R3")]
    [InlineData(false)]
    [InlineData(true)]
    public void CorruptedCffFonts_NeverThrow(bool cidKeyed)
    {
        var original = SyntheticCff.Font(cidKeyed);
        var cff = new SfntInspector(original).TableOffset("CFF ");

        // Fixed seed: every run tries the same mutations. Most of them hit the CFF table.
        var random = new Random(20261224);
        for (var attempt = 0; attempt < 20_000; attempt++)
        {
            var data = (byte[])original.Clone();
            for (var change = random.Next(1, 6); change > 0; change--)
            {
                var from = random.Next(4) == 0 ? 0 : cff;
                data[random.Next(from, data.Length)] = (byte)(random.Next(4) == 0 ? 0xFF : random.Next(256));
            }

            AssertUsableOrRejected(data);
        }
    }

    [Fact]
    [Spec("FNT-002/R2")]
    public void BasicShaper_MapsCharactersOfACffFont()
    {
        var run = new BasicTextShaper().Shape("HA€", Serif);

        Assert.Same(Serif, run.Font);
        Assert.Equal([41, 34, 1845], run.Glyphs.Select(static g => (int)g.GlyphId));
        Assert.Equal([730, 695, 465], run.Glyphs.Select(static g => (int)g.AdvanceX));
    }

    [Fact]
    [Spec("FNT-002/R2")]
    public void OpenTypeShaper_AppliesLigaturesAndKerningOfACffFont()
    {
        var shaper = new OpenTypeTextShaper();

        var office = shaper.Shape("office", Serif);
        var kerned = shaper.Shape("AV", Serif);

        Assert.True(office.Glyphs.Count < "office".Length, "no ligature was formed");
        Assert.True(kerned.Glyphs[0].AdvanceX < Serif.GetAdvanceWidth(Serif.GetGlyphId('A')), "AV was not kerned");
    }

    [Fact]
    [Spec("FNT-002/R3")]
    public void CffFont_IsType0WithCidFontType0Descendant()
    {
        var revision = Write(Serif, (41, "H"), (42, "I"), (1845, "€"));

        var type0 = PdfObjects.Dictionary(revision, 1);
        Assert.Matches(
            @"^<< /Type /Font /Subtype /Type0 /BaseFont /[A-Z]{6}\+LibertinusSerif-Regular-Identity-H /Encoding /Identity-H /DescendantFonts \[\d+ 0 R\] /ToUnicode \d+ 0 R >>$",
            type0);
        var cid = Descendant(revision);
        Assert.Matches(@"/Type /Font /Subtype /CIDFontType0 /BaseFont /[A-Z]{6}\+LibertinusSerif-Regular ", cid);
        Assert.Contains("/CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >>", cid, StringComparison.Ordinal);
        Assert.Contains($"/W [41 [730 {Serif.GetAdvanceWidth(42)}] 1845 [465]]", cid, StringComparison.Ordinal);
        Assert.DoesNotContain("/CIDToGIDMap", cid, StringComparison.Ordinal);

        var descriptor = PdfObjects.Dictionary(revision, PdfObjects.Reference(cid, "FontDescriptor"));
        Assert.Matches(@"/FontName /[A-Z]{6}\+LibertinusSerif-Regular /Flags 4 /FontBBox \[-6275 -256 6171 1125\]", descriptor);
        Assert.Matches(@"/FontFile3 \d+ 0 R >>$", descriptor);
        Assert.DoesNotContain("/FontFile2", descriptor, StringComparison.Ordinal);
        var file = PdfObjects.Dictionary(revision, PdfObjects.Reference(descriptor, "FontFile3"));
        Assert.Matches(@"^<< /Subtype /CIDFontType0C /Filter /FlateDecode /Length \d+ >>$", file);

        var cmap = ToUnicodeMap.Parse(PdfObjects.Stream(revision, PdfObjects.Reference(type0, "ToUnicode")));
        Assert.Equal("€", cmap[1845]);
    }

    [Fact]
    [Spec("FNT-002/R3")]
    public void Subset_IsCidKeyedWithIdentityCharsetAndOnlyUsedOutlines()
    {
        var revision = Write(Serif, (41, "H"), (1845, "€"));
        var program = FontFile(revision);
        var subset = new CffInspector(program);
        Assert.True(Serif.TryGetTable("CFF ", out var table));
        var original = CffFont.Parse(table, Serif.GlyphCount);

        Assert.Equal(1230, subset.FirstOperator); // ROS
        Assert.Equal(["Adobe", "Identity"], subset.TopDict[1230].Take(2).Select(sid => subset.Strings[sid - 391]));
        Assert.Equal([2793], subset.TopDict[1234]); // CIDCount
        Assert.Equal(Enumerable.Range(0, 2793), subset.Charset());
        Assert.Contains($"/BaseFont /{subset.Name} ", Descendant(revision), StringComparison.Ordinal);
        Assert.Equal(2793, subset.CharStrings.Count);
        for (var glyph = 0; glyph < 2793; glyph++)
        {
            byte[] expected = glyph is 0 or 41 or 1845 ? original.CharStrings[glyph].ToArray() : [14];
            Assert.Equal(expected, subset.CharStrings[glyph]);
        }

        Assert.True(program.Length < table.Length / 2, $"subset has {program.Length} of {table.Length} bytes");
    }

    [Fact]
    [Spec("FNT-002/R3")]
    public void CidKeyedSource_IsRenumberedAndKeepsTheFontDictsAndSubroutinesInUse()
    {
        var subset = new CffInspector(FontFile(Write(TestFonts.Parse(SyntheticCff.Font(cidKeyed: true)), (1, "A"))));

        Assert.Equal([0, 1, 2, 3], subset.Charset());
        Assert.Equal([4], subset.TopDict[1234]);
        Assert.Equal([0, 0, 1, 0], Enumerable.Range(0, 4).Select(subset.FontDictOf));
        Assert.Equal(SyntheticCff.CharStrings[1], subset.CharStrings[1]);
        Assert.Equal([14], subset.CharStrings[2]);
        Assert.Equal(SyntheticCff.RectangleSubr, Assert.Single(subset.GlobalSubrs));
        Assert.Equal(SyntheticCff.RectangleSubr, Assert.Single(subset.LocalSubrs(0)));
        Assert.Empty(subset.LocalSubrs(1)); // no used glyph
    }

    [Fact]
    [Spec("FNT-002/R3")]
    public void NameKeyedSource_BecomesOneFontDict()
    {
        var subset = new CffInspector(FontFile(Write(TestFonts.Parse(SyntheticCff.Font(cidKeyed: false)), (2, "B"))));

        Assert.Single(subset.FontDicts);
        Assert.Equal(SyntheticCff.CharStrings[2], subset.CharStrings[2]);
        Assert.Equal(SyntheticCff.RectangleSubr, Assert.Single(subset.LocalSubrs(0)));
    }

    [Fact]
    [Spec("FNT-002/R3")]
    public void Subset_IsDeterministicAndItsTagDependsOnTheGlyphs()
    {
        Assert.Equal(Write(Serif, (41, "H")).Bytes.ToArray(), Write(Serif, (41, "H")).Bytes.ToArray());
        Assert.NotEqual(
            PdfObjects.Dictionary(Write(Serif, (41, "H")), 1).Split('+')[0],
            PdfObjects.Dictionary(Write(Serif, (42, "I")), 1).Split('+')[0]);
    }

    private static CosRevision Write(TrueTypeFont font, params (ushort GlyphId, string Text)[] glyphs)
    {
        var writer = new CosWriter();
        var reference = writer.Reserve();
        var embedded = new EmbeddedFont(font);
        foreach (var (glyphId, text) in glyphs)
        {
            embedded.TryMap(glyphId, text);
        }

        embedded.WriteTo(writer, reference);
        return writer.Finish(new CosDictionary { ["Root"] = reference });
    }

    private static string Descendant(CosRevision revision) =>
        PdfObjects.Dictionary(revision, PdfObjects.Reference(PdfObjects.Dictionary(revision, 1), "DescendantFonts"));

    private static byte[] FontFile(CosRevision revision)
    {
        var descriptor = PdfObjects.Dictionary(revision, PdfObjects.Reference(Descendant(revision), "FontDescriptor"));
        return PdfObjects.Stream(revision, PdfObjects.Reference(descriptor, "FontFile3"));
    }

    private static void AssertRejected(byte[] data, string expected)
    {
        Assert.False(TrueTypeFont.TryParse(data, out var font, out var error));
        Assert.Null(font);
        Assert.Contains(expected, error, StringComparison.OrdinalIgnoreCase);
    }

    // A font that parses must be safe to shape with and to embed.
    private static void AssertUsableOrRejected(byte[] data)
    {
        if (!TrueTypeFont.TryParse(data, out var font, out var error))
        {
            Assert.NotEmpty(error);
            return;
        }

        var run = new OpenTypeTextShaper().Shape("ABC", font);
        var writer = new CosWriter();
        var reference = writer.Reserve();
        var embedded = new EmbeddedFont(font);
        new ContentStreamBuilder().ShowGlyphRun(run, embedded, "F1", 12, 0, 0);
        embedded.WriteTo(writer, reference);
        _ = writer.Finish(new CosDictionary { ["Root"] = reference });
    }
}
