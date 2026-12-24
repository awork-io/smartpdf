using SmartPdf.Core.Text;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Text;

public sealed class BasicTextShaperTests
{
    private readonly BasicTextShaper _shaper = new();

    [Fact]
    [Spec("FNT-001/R2")]
    public void Shape_MapsEachScalarThroughCmapAndHmtx()
    {
        var run = _shaper.Shape("Hé €", TestFonts.NotoSans);

        Assert.Equal("Hé €", run.Text);
        Assert.Same(TestFonts.NotoSans, run.Font);
        Assert.Equal(
            [new ShapedGlyph(43, 741, 0, 0, 0), new ShapedGlyph(171, 564, 0, 0, 1), new ShapedGlyph(3, 260, 0, 0, 2), new ShapedGlyph(538, 572, 0, 0, 3)],
            run.Glyphs);
    }

    [Fact]
    [Spec("FNT-001/R2")]
    public void Clusters_AreUtf16IndicesAcrossSurrogatePairs()
    {
        var run = _shaper.Shape("A\U0001D670B", TestFonts.DejaVuSansMono);

        Assert.Equal([0, 1, 3], run.Glyphs.Select(static g => g.ClusterIndex));
        Assert.Equal(3263, run.Glyphs[1].GlyphId);
        Assert.Equal("\U0001D670", run.GetClusterText(1));
        Assert.Equal("B", run.GetClusterText(3));
    }

    [Fact]
    [Spec("FNT-001/R2")]
    public void UnmappedAndInvalidInput_YieldGlyphsInsteadOfErrors()
    {
        var run = _shaper.Shape("中\uD800", TestFonts.NotoSans);

        Assert.Equal(0, run.Glyphs[0].GlyphId);
        Assert.Equal(TestFonts.NotoSans.GetGlyphId(0xFFFD), run.Glyphs[1].GlyphId);
        Assert.Empty(_shaper.Shape(string.Empty, TestFonts.NotoSans).Glyphs);
    }

    [Fact]
    [Spec("FNT-001/R2")]
    public void ClusterText_SpansToTheNextClusterInEitherDirection()
    {
        var font = TestFonts.NotoSans;
        var ligature = new GlyphRun("ffix", font, [new ShapedGlyph(1, 10, 0, 0, 0), new ShapedGlyph(2, 10, 0, 0, 3)]);
        var rightToLeft = new GlyphRun("abc", font, [new ShapedGlyph(1, 10, 0, 0, 2), new ShapedGlyph(2, 10, 0, 0, 0)]);

        Assert.Equal("ffi", ligature.GetClusterText(0));
        Assert.Equal("c", rightToLeft.GetClusterText(2));
        Assert.Equal("ab", rightToLeft.GetClusterText(0));
    }

    [Fact]
    [Spec("FNT-001/R2")]
    public void GlyphRun_RejectsAShaperThatBreaksTheContract()
    {
        var font = TestFonts.NotoSans;

        Assert.Throws<ArgumentException>(() => new GlyphRun("a", font, [new ShapedGlyph(1, 10, 0, 0, 1)]));
        Assert.Throws<ArgumentException>(() => new GlyphRun("a", font, [new ShapedGlyph(60000, 10, 0, 0, 0)]));
    }
}
