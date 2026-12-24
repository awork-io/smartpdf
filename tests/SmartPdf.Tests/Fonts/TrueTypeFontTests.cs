using SmartPdf.Core.Fonts;
using Xunit;

namespace SmartPdf.Tests.Fonts;

public sealed class TrueTypeFontTests
{
    [Fact]
    [Spec("FNT-001/R1")]
    public void NotoSans_ExposesHeaderAndNamingMetrics()
    {
        var font = TestFonts.NotoSans;

        Assert.Equal(1000, font.UnitsPerEm);
        Assert.Equal(4688, font.GlyphCount);
        Assert.Equal(new FontBoundingBox(-621, -394, 2800, 1347), font.BoundingBox);
        Assert.Equal((1069, -293, 0), (font.Ascender, font.Descender, font.LineGap));
        Assert.Equal((536, 714), (font.XHeight, font.CapHeight));
        Assert.Equal(400, font.WeightClass);
        Assert.Equal(0, font.EmbeddingFlags);
        Assert.False(font.IsRestrictedLicense);
        Assert.False(font.IsFixedPitch);
        Assert.False(font.IsItalic);
        Assert.Equal(0, font.ItalicAngle);
        Assert.Equal("NotoSans-Regular", font.PostScriptName);
        Assert.Equal("Noto Sans", font.FamilyName);
    }

    [Theory]
    [Spec("FNT-001/R1")]
    [InlineData(0x20, 3, 260)]
    [InlineData(0x48, 43, 741)]
    [InlineData(0xE9, 171, 564)]
    [InlineData(0x20AC, 538, 572)]
    [InlineData(0x2215, 18, 372)]
    [InlineData(0x4E2D, 0, 600)] // unmapped: .notdef
    public void NotoSans_MapsCodePointsAndAdvances(int codePoint, int glyphId, int advance)
    {
        var font = TestFonts.NotoSans;

        Assert.Equal(glyphId, font.GetGlyphId(codePoint));
        if (glyphId != 0)
        {
            Assert.Equal(advance, font.GetAdvanceWidth((ushort)glyphId));
        }
    }

    [Fact]
    [Spec("FNT-001/R1")]
    public void NotoSans_ReportsGlyphBoundsIncludingEmptyGlyphs()
    {
        var font = TestFonts.NotoSans;

        Assert.Equal(new FontBoundingBox(97, 0, 643, 714), font.GetGlyphBounds(43));
        Assert.Equal(default, font.GetGlyphBounds(3));
        Assert.Equal(97, font.GetLeftSideBearing(43));
    }

    [Fact]
    [Spec("FNT-001/R1")]
    public void DejaVu_ReadsFormat12AndTrailingMetrics()
    {
        var font = TestFonts.DejaVuSansMono;

        Assert.Equal(2048, font.UnitsPerEm);
        Assert.True(font.IsFixedPitch);
        Assert.Equal(3263, font.GetGlyphId(0x1D670));
        Assert.Equal(1233, font.GetAdvanceWidth(3263)); // beyond numberOfHMetrics
        Assert.Equal(font.Ascender, font.CapHeight); // OS/2 version 1 has no cap height
    }

    [Theory]
    [Spec("FNT-001/R1")]
    [InlineData(false)]
    [InlineData(true)]
    public void Synthetic_ReadsBothLocaFormats(bool longLoca)
    {
        var synthetic = new SyntheticFont { LongLoca = longLoca };
        synthetic.Glyphs.Add(SyntheticFont.SimpleGlyph(10, -20, 300, 400));
        synthetic.Glyphs.Add([]);

        var font = TestFonts.Parse(synthetic.Build());

        Assert.Equal(new FontBoundingBox(10, -20, 300, 400), font.GetGlyphBounds(1));
        Assert.Equal(default, font.GetGlyphBounds(2));
    }

    [Fact]
    [Spec("FNT-001/R1")]
    public void Synthetic_ReadsFormat4DeltaAndIndexedSegments()
    {
        var synthetic = new SyntheticFont { Cmap = SyntheticFont.CmapTable((3, 1, SyntheticFont.CmapFormat4((0x41, 0x43, 1), (0x61, 0x61, 3)))) };
        AddGlyphs(synthetic, 3);
        var font = TestFonts.Parse(synthetic.Build());

        Assert.Equal([1, 2, 3, 3, 0, 0], Map(font, 0x41, 0x42, 0x43, 0x61, 0x40, 0x44));

        // idRangeOffset: entries pass through idDelta, except 0, which stays .notdef.
        synthetic.Cmap = SyntheticFont.CmapTable((3, 1, SyntheticFont.CmapFormat4Indexed(0x30, delta: 1, 2, 0, 1)));
        font = TestFonts.Parse(synthetic.Build());

        Assert.Equal([3, 0, 2, 0], Map(font, 0x30, 0x31, 0x32, 0x33));
    }

    [Fact]
    [Spec("FNT-001/R1")]
    public void Synthetic_PrefersFormat12AndIgnoresGlyphsOutOfRange()
    {
        var synthetic = new SyntheticFont
        {
            Cmap = SyntheticFont.CmapTable(
                (3, 1, SyntheticFont.CmapFormat4((0x41, 0x41, 1))),
                (3, 10, SyntheticFont.CmapFormat12((0x41, 0x41, 2), (0x1F600, 0x1F601, 1), (0x20000, 0x20000, 900)))),
        };
        AddGlyphs(synthetic, 2);

        var font = TestFonts.Parse(synthetic.Build());

        Assert.Equal(2, font.GetGlyphId(0x41));
        Assert.Equal(2, font.GetGlyphId(0x1F601));
        Assert.Equal(0, font.GetGlyphId(0x20000));
        Assert.Equal(0, font.GetGlyphId(-1));
    }

    [Fact]
    [Spec("FNT-001/R1")]
    public void Synthetic_RepeatsTheLastAdvanceAndReadsNames()
    {
        var synthetic = new SyntheticFont { Advances = [500, 650], LeftSideBearings = [1, 2, 3] };
        AddGlyphs(synthetic, 2);
        synthetic.Extra["name"] = SyntheticFont.NameTable("Test-Font", "Test Font");

        var font = TestFonts.Parse(synthetic.Build());

        Assert.Equal(650, font.GetAdvanceWidth(2));
        Assert.Equal(3, font.GetLeftSideBearing(2));
        Assert.Equal("Test-Font", font.PostScriptName);
        Assert.Equal("Test Font", font.FamilyName);
    }

    [Fact]
    [Spec("FNT-001/R1")]
    public void Metrics_RejectGlyphIdsOutsideTheFont()
    {
        var font = TestFonts.Parse(new SyntheticFont().Build());

        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetAdvanceWidth(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetGlyphBounds(1));
    }

    private static IEnumerable<int> Map(TrueTypeFont font, params int[] codePoints) =>
        codePoints.Select(c => (int)font.GetGlyphId(c));

    private static void AddGlyphs(SyntheticFont font, int count)
    {
        for (var i = 0; i < count; i++)
        {
            font.Glyphs.Add(SyntheticFont.SimpleGlyph(0, 0, 100, 100));
        }
    }
}
