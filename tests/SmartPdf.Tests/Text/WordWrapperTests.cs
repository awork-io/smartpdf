using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Text;

public sealed class WordWrapperTests
{
    private const double Size = 12;
    private static readonly BasicTextShaper Shaper = new();

    [Fact]
    [Spec("TXT-001/R3")]
    public void Words_WrapAtTheLastOpportunityThatFits()
    {
        var max = Math.Max(Width("The quick"), Width("brown fox"));

        var lines = Wrap("The quick brown fox", max);

        Assert.Equal(["The quick", "brown fox"], lines.Select(static l => l.Text));
        Assert.Equal([0, 10], lines.Select(static l => l.Start));
        Assert.Equal([Width("The quick"), Width("brown fox")], lines.Select(static l => l.Width));
    }

    [Fact]
    [Spec("TXT-001/R3")]
    public void TrailingSpaces_DoNotCountTowardTheWidth() =>
        AssertLines("ab     cd", Width("ab"), "ab", "cd");

    [Fact]
    [Spec("TXT-001/R3")]
    public void NonBreakingSpace_KeepsItsWordsTogether() =>
        AssertLines("a 10\u00A0km", Width("10\u00A0km"), "a", "10\u00A0km");

    [Fact]
    [Spec("TXT-001/R3")]
    public void HardLineBreaks_EndLines()
    {
        AssertLines("a\n\nb\r\n", 500, "a", string.Empty, "b");
        AssertLines("\n", 500, string.Empty);
        AssertLines(string.Empty, 500);
    }

    [Fact]
    [Spec("TXT-001/R3")]
    public void WordWiderThanTheLine_SplitsBetweenGraphemeClusters()
    {
        AssertLines("e\u0301e\u0301e\u0301", Width("e\u0301e\u0301"), "e\u0301e\u0301", "e\u0301");
        AssertLines("ab cdefgh", Width("cde"), "ab", "cde", "fgh");

        // Too narrow for any cluster: one per line, never an empty line and never half a surrogate pair.
        AssertLines("e\u0301𝔸", 0.1, "e\u0301", "𝔸");
    }

    [Fact]
    [Spec("TXT-001/R3")]
    public void EachLine_IsShapedAgainAndStillFits()
    {
        // This shaper widens the last glyph of whatever it shapes, as a swash form at a line end would.
        var shaper = new WideEndShaper();
        var max = Width("aa bb");

        var lines = WordWrapper.Wrap("aa bb cc", TestFonts.NotoSans, Size, max, shaper);

        Assert.Equal(["aa", "bb", "cc"], lines.Select(static l => l.Text));
        Assert.All(lines, line => Assert.True(line.Width <= max));
    }

    [Fact]
    [Spec("TXT-001/R3")]
    public void RandomText_KeepsEveryVisibleCharacterAndFits()
    {
        string[] parts = ["a", "bcd", "-", " ", "  ", "\u00A0", "\u200B", "\n", "\r\n", "e\u0301", "\u0301", "𝔸", "日", "。", "\u3000"];
        var random = new Random(1);
        for (var round = 0; round < 2000; round++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(30)).Select(_ => parts[random.Next(parts.Length)]));
            var max = random.Next(1, 80);

            var lines = Wrap(text, max);

            var end = 0;
            foreach (var line in lines)
            {
                Assert.True(line.Start >= end, text);
                Assert.True(IsDropped(text[end..line.Start]), text);
                Assert.Equal(line.Text, text.Substring(line.Start, line.Text.Length));
                Assert.True(line.Width <= max || GraphemeSegmenter.Boundaries(line.Text).Count == 1, text);
                end = line.Start + line.Text.Length;
            }

            Assert.True(IsDropped(text[end..]), text);
            Assert.Equal(lines.Select(static l => l.Text), Wrap(text, max).Select(static l => l.Text));
        }
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(12, 0)]
    [InlineData(12, double.NaN)]
    [InlineData(double.PositiveInfinity, 100)]
    [Spec("TXT-001/R3")]
    public void SizeAndWidth_MustBePositive(double size, double width) =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => WordWrapper.Wrap("a", TestFonts.NotoSans, size, width, Shaper));

    // Only breaking spaces and hard line breaks may be left out of the lines; no-break spaces may not.
    private static bool IsDropped(string gap) => gap.All(static c => c is ' ' or '\u3000' or '\r' or '\n');

    private static double Width(string text) =>
        Shaper.Shape(text, TestFonts.NotoSans).Glyphs.Sum(static g => g.AdvanceX) * Size / TestFonts.NotoSans.UnitsPerEm;

    private static List<TextLine> Wrap(string text, double maxWidth) =>
        WordWrapper.Wrap(text, TestFonts.NotoSans, Size, maxWidth, Shaper);

    private static void AssertLines(string text, double maxWidth, params string[] expected) =>
        Assert.Equal(expected, Wrap(text, maxWidth).Select(static l => l.Text));

    private sealed class WideEndShaper : ITextShaper
    {
        public GlyphRun Shape(string text, TrueTypeFont font, ShapingOptions? options = null)
        {
            var glyphs = Shaper.Shape(text, font).Glyphs.ToArray();
            if (glyphs.Length > 0)
            {
                glyphs[^1] = glyphs[^1] with { AdvanceX = glyphs[^1].AdvanceX + 500 };
            }

            return new GlyphRun(text, font, glyphs);
        }
    }
}
