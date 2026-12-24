using System.Text;
using SmartPdf.Core.Content;
using Xunit;

namespace SmartPdf.Tests.Content;

public sealed class ToUnicodeCMapTests
{
    [Fact]
    [Spec("FNT-001/R5")]
    public void CMap_DeclaresTwoByteCodesAndUtf16Targets()
    {
        var cmap = Create((3, " "), (900, "\U0001D670"), (901, "ffi"));

        Assert.Contains("1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n", cmap, StringComparison.Ordinal);
        Assert.Contains("/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n", cmap, StringComparison.Ordinal);
        Assert.Contains("3 beginbfchar\n<0003> <0020>\n<0384> <D835DE70>\n<0385> <006600660069>\nendbfchar\n", cmap, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("FNT-001/R5")]
    public void ConsecutiveGlyphsAndCharacters_BecomeARange()
    {
        var cmap = Create((0x24, "A"), (0x25, "B"), (0x26, "C"), (0x28, "D"));

        Assert.Contains("1 beginbfchar\n<0028> <0044>\nendbfchar\n", cmap, StringComparison.Ordinal);
        Assert.Contains("1 beginbfrange\n<0024> <0026> <0041>\nendbfrange\n", cmap, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("FNT-001/R5")]
    [InlineData(0x00FF, "a", "b")] // source codes cross a byte boundary
    [InlineData(0x0010, "\u00FF", "\u0100")] // targets cross a byte boundary
    public void Ranges_StopAtByteBoundaries(int glyphId, string first, string second)
    {
        var cmap = Create(((ushort)glyphId, first), ((ushort)(glyphId + 1), second));

        Assert.DoesNotContain("beginbfrange", cmap, StringComparison.Ordinal);
        Assert.Contains("2 beginbfchar\n", cmap, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("FNT-001/R5")]
    [InlineData(2)] // isolated characters: bfchar
    [InlineData(1)] // consecutive pairs: bfrange
    public void Blocks_HoldAtMost100Entries(int step)
    {
        // Pairs (step 1) or singletons (step 2) separated by gaps.
        var expected = Enumerable.Range(0, 250)
            .SelectMany(i => Enumerable.Range(0, step == 1 ? 2 : 1).Select(j => (Code: (ushort)((i * 4) + j), Text: ((char)(0x4E00 + (i * 4) + j)).ToString())))
            .ToArray();

        var cmap = Create(expected);

        var parsed = ToUnicodeMap.Parse(Encoding.ASCII.GetBytes(cmap));
        Assert.Equal(expected.ToDictionary(static e => (int)e.Code, static e => e.Text), parsed);
        Assert.Contains($"100 beginbf{(step == 1 ? "range" : "char")}\n", cmap, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("FNT-001/R5")]
    public void EmptyMap_HasNoBlocks() => Assert.DoesNotContain("beginbf", Create(), StringComparison.Ordinal);

    private static string Create(params (ushort GlyphId, string Text)[] entries) =>
        Encoding.ASCII.GetString(ToUnicodeCMap.Create([.. entries.Select(static e => KeyValuePair.Create(e.GlyphId, e.Text))]));
}
