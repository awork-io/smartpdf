using SmartPdf.Core.Text;
using Xunit;

namespace SmartPdf.Tests.Text;

public sealed class BidiTests
{
    private const TextDirection Ltr = TextDirection.LeftToRight;
    private const TextDirection Rtl = TextDirection.RightToLeft;

    [Fact]
    [Spec("TXT-003/R1")]
    public void UnicodeBidiCharacterTest_PassesEveryCase()
    {
        var failures = BidiTestFile.CharacterTestFailures(out var count);

        Assert.True(count > 90_000, $"Only {count} cases read.");
        Assert.True(failures.Count == 0, $"{failures.Count} of {count} cases fail:\n{string.Join('\n', failures.Take(20))}");
    }

    [Fact]
    [Spec("TXT-003/R1")]
    public void UnicodeBidiClassTest_PassesEveryCase()
    {
        var failures = BidiTestFile.ClassTestFailures(out var count);

        Assert.True(count > 700_000, $"Only {count} cases read.");
        Assert.True(failures.Count == 0, $"{failures.Count} of {count} cases fail:\n{string.Join('\n', failures.Take(20))}");
    }

    [Theory]
    [InlineData("abc שלום", 0)]
    [InlineData("שלום abc", 1)]
    [InlineData("123 مرحبا", 1)]
    [InlineData("\u2067abc\u2069 def", 0)]
    [InlineData("123 ...", 0)]
    [InlineData("", 0)]
    [Spec("TXT-003/R1")]
    public void ParagraphLevel_ComesFromTheFirstStrongCharacter(string text, int level) =>
        Assert.Equal(level, BidiAlgorithm.Analyze(text).ParagraphLevel);

    [Fact]
    [Spec("TXT-003/R1")]
    public void MixedText_ReordersRunsAndKeepsNumbersLeftToRight()
    {
        // Logical: "Total: " then Hebrew "price 42 euro" then " net".
        var text = "Total: מחיר 42 אירו net";

        var runs = BidiAlgorithm.Analyze(text).GetVisualRuns();

        Assert.Equal(
            [("Total: ", Ltr), (" אירו", Rtl), ("42", Ltr), ("מחיר ", Rtl), (" net", Ltr)],
            runs.Select(r => (text.Substring(r.Start, r.Length), r.Direction)));
        Assert.Equal([0, 1, 2, 1, 0], runs.Select(static r => r.Level));
    }

    [Fact]
    [Spec("TXT-003/R1")]
    public void ExplicitDirection_OverridesTheFirstStrongCharacter()
    {
        var text = "abc אבג";

        var runs = BidiAlgorithm.Analyze(text, Rtl).GetVisualRuns();

        // The space takes the paragraph direction, so it goes with the Hebrew letters, to the left of "abc".
        Assert.Equal([new BidiRun(3, 4, 1), new BidiRun(0, 3, 2)], runs);
    }

    [Fact]
    [Spec("TXT-003/R1")]
    public void VisualRuns_OfALineResetTrailingSpacesToTheParagraphLevel()
    {
        var paragraph = BidiAlgorithm.Analyze("ab אבג דהו");

        var runs = paragraph.GetVisualRuns(0, 7);

        Assert.Equal([new BidiRun(0, 3, 0), new BidiRun(3, 3, 1), new BidiRun(6, 1, 0)], runs);
    }

    [Fact]
    [Spec("TXT-003/R1")]
    public void SurrogatePairs_ShareOneLevel()
    {
        var paragraph = BidiAlgorithm.Analyze("a \U00010900\U00010901 b");

        Assert.Equal([0, 0, 1, 1, 1, 1, 0, 0], paragraph.Levels.Select(static l => (int)l));
    }

    [Theory]
    [InlineData('(', ')')]
    [InlineData(']', '[')]
    [InlineData('<', '>')]
    [InlineData('«', '»')]
    [InlineData('a', 'a')]
    [Spec("TXT-003/R1")]
    public void Mirror_PairsBracketsAndQuotes(char character, char mirrored) =>
        Assert.Equal(mirrored, BidiAlgorithm.Mirror(character));

    [Fact]
    [Spec("TXT-003/R1")]
    public void DeeplyNestedInput_StaysWithinTheDepthLimit()
    {
        var text = string.Concat(Enumerable.Repeat("\u2067\u202B(", 20_000)) + "א" + new string(')', 20_000);

        var paragraph = BidiAlgorithm.Analyze(text);

        Assert.All(paragraph.Levels, static level => Assert.InRange(level, 0, 126));
    }
}
