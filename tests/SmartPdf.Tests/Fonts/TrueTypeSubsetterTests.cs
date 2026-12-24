using SmartPdf.Core.Fonts;
using Xunit;

namespace SmartPdf.Tests.Fonts;

public sealed class TrueTypeSubsetterTests
{
    [Fact]
    [Spec("FNT-001/R4")]
    public void Subset_RetainsGlyphIdsAndEmptiesUnusedOutlines()
    {
        var full = new SfntInspector(TestFonts.Bytes("NotoSans-Regular.ttf"));

        var subset = new SfntInspector(TrueTypeSubsetter.Subset(TestFonts.NotoSans, [43]));

        Assert.Equal(full.GlyphCount, subset.GlyphCount);
        AssertSameOutline(full, subset, 43);
        AssertSameOutline(full, subset, 0); // .notdef is always kept
        Assert.True(subset.Glyph(44).IsEmpty);
        Assert.True(subset.Glyph(171).IsEmpty);
    }

    [Fact]
    [Spec("FNT-001/R4")]
    public void Subset_KeepsAccentComponents()
    {
        var full = new SfntInspector(TestFonts.Bytes("NotoSans-Regular.ttf"));
        var components = Components(full.Glyph(171));

        var subset = new SfntInspector(TrueTypeSubsetter.Subset(TestFonts.NotoSans, [171]));

        Assert.NotEmpty(components);
        Assert.All(components, id => AssertSameOutline(full, subset, id));
    }

    [Theory]
    [Spec("FNT-001/R4")]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    [InlineData(false, 4)]
    [InlineData(true, 8)]
    public void Subset_FollowsNestedCompositesAndSurvivesCycles(bool words, int scaleBytes)
    {
        var synthetic = new SyntheticFont();
        synthetic.Glyphs.Add(SyntheticFont.CompositeGlyph(words, scaleBytes, 2, 3)); // 1 -> 2, 3
        synthetic.Glyphs.Add(SyntheticFont.CompositeGlyph(words, scaleBytes, 4)); // 2 -> 4
        synthetic.Glyphs.Add(SyntheticFont.SimpleGlyph(0, 0, 3, 3));
        synthetic.Glyphs.Add(SyntheticFont.CompositeGlyph(words, scaleBytes, 2)); // 4 -> 2 (cycle)
        synthetic.Glyphs.Add(SyntheticFont.SimpleGlyph(0, 0, 5, 5));
        var data = synthetic.Build();

        var subset = new SfntInspector(TrueTypeSubsetter.Subset(TestFonts.Parse(data), [1]));

        Assert.All(Enumerable.Range(0, 5), id => AssertSameOutline(new SfntInspector(data), subset, id));
        Assert.True(subset.Glyph(5).IsEmpty);
    }

    [Fact]
    [Spec("FNT-001/R4")]
    public void Subset_HasValidDirectoryAndChecksums()
    {
        var bytes = TrueTypeSubsetter.Subset(TestFonts.NotoSans, [43, 171]);

        var subset = new SfntInspector(bytes);

        // Noto Sans has no cvt or fpgm; cmap, name and layout tables are not needed in a PDF.
        Assert.Equal("glyf head hhea hmtx loca maxp prep", string.Join(' ', subset.Tags));
        foreach (var tag in subset.Tags)
        {
            Assert.Equal(0, subset.TableOffset(tag) % 4);
            var table = subset.Table(tag).ToArray();
            if (tag == "head")
            {
                table.AsSpan(8, 4).Clear();
            }

            Assert.Equal(SfntInspector.Checksum(table), subset.DeclaredChecksum(tag));
        }

        Assert.Equal(0xB1B0AFBAU, SfntInspector.Checksum(bytes));
    }

    [Fact]
    [Spec("FNT-001/R4")]
    public void Subset_PicksTheLocaFormatThatFits()
    {
        Assert.False(new SfntInspector(TrueTypeSubsetter.Subset(TestFonts.NotoSans, [43])).IsLongLoca);

        var all = Enumerable.Range(0, TestFonts.NotoSans.GlyphCount).Select(static i => (ushort)i);
        var complete = new SfntInspector(TrueTypeSubsetter.Subset(TestFonts.NotoSans, all));

        Assert.True(complete.IsLongLoca);
        AssertSameOutline(new SfntInspector(TestFonts.Bytes("NotoSans-Regular.ttf")), complete, 4687);
    }

    [Fact]
    [Spec("FNT-001/R4")]
    public void Subset_IsSmallerAndIndependentOfRequestOrder()
    {
        var subset = TrueTypeSubsetter.Subset(TestFonts.NotoSans, [43, 171, 3]);

        Assert.Equal(subset, TrueTypeSubsetter.Subset(TestFonts.NotoSans, [3, 171, 43, 43]));
        Assert.True(subset.Length < TestFonts.Bytes("NotoSans-Regular.ttf").Length / 5, $"{subset.Length} bytes");
    }

    [Fact]
    [Spec("FNT-001/R4")]
    public void Subset_RejectsGlyphIdsOutsideTheFont() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TrueTypeSubsetter.Subset(TestFonts.NotoSans, [60000]));

    private static void AssertSameOutline(SfntInspector full, SfntInspector subset, int glyphId)
    {
        var expected = full.Glyph(glyphId);
        var actual = subset.Glyph(glyphId);

        // Subset glyphs may carry alignment padding.
        Assert.True(actual.Length >= expected.Length && actual[..expected.Length].SequenceEqual(expected), $"glyph {glyphId}");
    }

    private static List<int> Components(ReadOnlySpan<byte> glyph)
    {
        var components = new List<int>();
        var position = 10;
        int flags;
        do
        {
            flags = (glyph[position] << 8) | glyph[position + 1];
            components.Add((glyph[position + 2] << 8) | glyph[position + 3]);
            position += 4 + ((flags & 1) != 0 ? 4 : 2) + ((flags & 8) != 0 ? 2 : (flags & 64) != 0 ? 4 : (flags & 128) != 0 ? 8 : 0);
        }
        while ((flags & 32) != 0);

        return components;
    }
}
