using System.Buffers.Binary;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using Xunit;

namespace SmartPdf.Tests.Fonts;

/// <summary>Fonts are document data: broken ones are reported, never thrown.</summary>
public sealed class TrueTypeFontRobustnessTests
{
    [Theory]
    [Spec("FNT-001/R1")]
    [InlineData(0x4F54544FU, "CFF")] // OTTO
    [InlineData(0x74746366U, "collection")] // ttcf
    [InlineData(0x12345678U, "sfnt")]
    public void UnsupportedContainers_AreReported(uint version, string expected) =>
        AssertRejected(new SyntheticFont { Version = version }.Build(), expected);

    [Theory]
    [Spec("FNT-001/R1")]
    [InlineData("head")]
    [InlineData("hhea")]
    [InlineData("maxp")]
    [InlineData("hmtx")]
    [InlineData("cmap")]
    [InlineData("loca")]
    [InlineData("glyf")]
    public void MissingRequiredTable_IsReported(string tag)
    {
        var synthetic = new SyntheticFont();
        synthetic.Omit.Add(tag);

        AssertRejected(synthetic.Build(), tag);
    }

    [Fact]
    [Spec("FNT-001/R1")]
    public void NonUnicodeCmap_IsReported() =>
        AssertRejected(new SyntheticFont { Cmap = SyntheticFont.CmapTable((1, 0, new byte[262])) }.Build(), "Unicode");

    [Fact]
    [Spec("FNT-001/R1")]
    public void CompositeReferencingAMissingGlyph_IsReported()
    {
        var synthetic = new SyntheticFont();
        synthetic.Glyphs.Add(SyntheticFont.CompositeGlyph(words: false, scaleBytes: 0, 9));

        AssertRejected(synthetic.Build(), "component");
    }

    [Fact]
    [Spec("FNT-001/R1")]
    public void LocaPastTheGlyfTable_IsReported()
    {
        var data = new SyntheticFont().Build();
        var inspector = new SfntInspector(data);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(inspector.TableOffset("loca") + 2), 0x7FFF);

        AssertRejected(data, "loca");
    }

    [Fact]
    [Spec("FNT-001/R1")]
    public void EmptyInput_IsReported() => AssertRejected([], "sfnt");

    [Fact]
    [Spec("FNT-001/R1")]
    public void TruncatedFonts_NeverThrow()
    {
        var data = TestFonts.Bytes("NotoSans-Regular.ttf");
        for (var length = 0; length < data.Length; length += 997)
        {
            AssertUsableOrRejected(data[..length]);
        }
    }

    [Fact]
    [Spec("FNT-001/R1")]
    [Spec("FNT-001/R4")]
    public void CorruptedFonts_NeverThrow()
    {
        var synthetic = new SyntheticFont { Advances = [500, 600] };
        synthetic.Glyphs.Add(SyntheticFont.SimpleGlyph(0, 0, 10, 10));
        synthetic.Glyphs.Add(SyntheticFont.CompositeGlyph(words: true, scaleBytes: 8, 1, 0));
        synthetic.Extra["name"] = SyntheticFont.NameTable("A", "B");
        synthetic.Cmap = SyntheticFont.CmapTable(
            (3, 1, SyntheticFont.CmapFormat4Indexed(0x41, delta: 0, 1, 2)),
            (3, 10, SyntheticFont.CmapFormat12((0x41, 0x42, 1))));
        var original = synthetic.Build();

        // Fixed seed: every run tries the same mutations.
        var random = new Random(20261224);
        for (var attempt = 0; attempt < 20_000; attempt++)
        {
            var data = (byte[])original.Clone();
            for (var change = random.Next(1, 6); change > 0; change--)
            {
                data[random.Next(data.Length)] = (byte)(random.Next(4) == 0 ? 0xFF : random.Next(256));
            }

            AssertUsableOrRejected(data);
        }
    }

    private static void AssertRejected(byte[] data, string expected)
    {
        Assert.False(TrueTypeFont.TryParse(data, out var font, out var error));
        Assert.Null(font);
        Assert.Contains(expected, error, StringComparison.OrdinalIgnoreCase);
    }

    // A font that parses must be safe to shape with and to subset.
    private static void AssertUsableOrRejected(byte[] data)
    {
        if (!TrueTypeFont.TryParse(data, out var font, out var error))
        {
            Assert.NotEmpty(error);
            return;
        }

        var run = new BasicTextShaper().Shape("ABé\U0001F600", font);
        foreach (var glyph in run.Glyphs)
        {
            _ = font.GetGlyphBounds(glyph.GlyphId);
            _ = font.GetLeftSideBearing(glyph.GlyphId);
        }

        Embed(font, run);
    }

    // The whole pipeline: content stream, subset and font objects.
    private static void Embed(TrueTypeFont font, GlyphRun run)
    {
        var writer = new CosWriter();
        var reference = writer.Reserve();
        var embedded = new EmbeddedFont(font);
        new ContentStreamBuilder().ShowGlyphRun(run, embedded, "F1", 12, 0, 0);
        embedded.WriteTo(writer, reference);
        _ = writer.Finish(new CosDictionary { ["Root"] = reference });
    }
}
