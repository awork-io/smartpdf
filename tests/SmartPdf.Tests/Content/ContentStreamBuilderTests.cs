using SmartPdf.Core.Content;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Content;

public sealed class ContentStreamBuilderTests
{
    [Fact]
    [Spec("FNT-001/R3")]
    public void Run_IsShownAsTwoByteGlyphIds()
    {
        var content = Show(new BasicTextShaper().Shape("Hé", TestFonts.NotoSans));

        Assert.Equal("BT\n/F1 12 Tf\n72 700.5 Td\n<002B00AB> Tj\nET\n", content);
    }

    [Fact]
    [Spec("FNT-001/R5")]
    public void SharedGlyphWithDifferentText_IsWrappedInActualText()
    {
        var content = Show(new BasicTextShaper().Shape("/\u2215/", TestFonts.NotoSans));

        Assert.Equal(
            "BT\n/F1 12 Tf\n72 700.5 Td\n<0012> Tj\n/Span << /ActualText <FEFF2215> >> BDC\n<0012> Tj\nEMC\n<0012> Tj\nET\n",
            content);
    }

    [Fact]
    [Spec("FNT-001/R5")]
    public void ClusterWithSeveralGlyphs_IsWrappedInActualText()
    {
        var content = Show(new GlyphRun("é", TestFonts.NotoSans, [Glyph('e', 0), Glyph('\u00B4', 0)]));

        Assert.Contains("/Span << /ActualText <FEFF00E9> >> BDC\n<", content, StringComparison.Ordinal);
        Assert.Contains("> Tj\nEMC\n", content, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("FNT-001/R2")]
    public void AdvancesAndOffsets_PositionGlyphs()
    {
        var font = TestFonts.NotoSans;
        var kerned = Glyph('A', 0) with { AdvanceX = Glyph('A', 0).AdvanceX - 50 };
        var shifted = Glyph('V', 1) with { OffsetX = 30 };

        Assert.Contains("[<0024> 50 <0039>] TJ\n", Show(new GlyphRun("AV", font, [kerned, Glyph('V', 1)])), StringComparison.Ordinal);
        Assert.Contains("[<0024> -30 <0039> 30] TJ\n", Show(new GlyphRun("AV", font, [Glyph('A', 0), shifted])), StringComparison.Ordinal);
        Assert.Contains(
            "<0024> Tj\n1.2 Ts\n<0039> Tj\n0 Ts\n",
            Show(new GlyphRun("AV", font, [Glyph('A', 0), Glyph('V', 1) with { OffsetY = 100 }])),
            StringComparison.Ordinal);
    }

    [Fact]
    [Spec("FNT-001/R3")]
    public void Run_MustUseTheSameFontAsTheResource()
    {
        var run = new BasicTextShaper().Shape("a", TestFonts.DejaVuSansMono);

        Assert.Throws<ArgumentException>(() => Show(run));
    }

    private static ShapedGlyph Glyph(char character, int cluster)
    {
        var id = TestFonts.NotoSans.GetGlyphId(character);
        return new ShapedGlyph(id, TestFonts.NotoSans.GetAdvanceWidth(id), 0, 0, cluster);
    }

    private static string Show(GlyphRun run)
    {
        var builder = new ContentStreamBuilder();
        builder.ShowGlyphRun(run, new EmbeddedFont(TestFonts.NotoSans), "F1", 12, 72, 700.5);
        return CosText.Latin1(builder.ToStream().Data);
    }
}
