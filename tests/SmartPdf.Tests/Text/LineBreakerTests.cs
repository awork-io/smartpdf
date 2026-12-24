using SmartPdf.Core.Text;
using Xunit;

namespace SmartPdf.Tests.Text;

public sealed class LineBreakerTests
{
    [Fact]
    [Spec("TXT-001/R2")]
    public void OfficialLineBreakTest_Passes()
    {
        var failures = UnicodeTestFile.Failures(
            "LineBreakTest.txt",
            static text => LineBreaker.Opportunities(text).Select(static o => o.Index),
            out var count);

        Assert.True(count > 19000, $"Only {count} cases read.");
        Assert.True(failures.Count == 0, $"{failures.Count} of {count} failed:\n{string.Join('\n', failures.Take(10))}");
    }

    [Theory]
    [InlineData("Hello, world", new[] { "Hello, ", "world" })]
    [InlineData("state-of-the-art", new[] { "state-", "of-", "the-", "art" })]
    [InlineData("a -5 b", new[] { "a ", "-5 ", "b" })] // no break after a minus sign
    [InlineData("10\u00A0km", new[] { "10\u00A0km" })] // no-break space
    [InlineData("1\u202F000 €", new[] { "1\u202F000 ", "€" })] // narrow no-break space
    [InlineData("soft\u00ADhyphen", new[] { "soft\u00AD", "hyphen" })]
    [InlineData("「日本語」。", new[] { "「日", "本", "語」。" })] // CJK punctuation stays with its character
    [InlineData("(a) b", new[] { "(a) ", "b" })]
    [Spec("TXT-001/R2")]
    public void Opportunities_SplitTextWhereALineMayEnd(string text, string[] expected)
    {
        var start = 0;
        var pieces = new List<string>();
        foreach (var opportunity in LineBreaker.Opportunities(text))
        {
            pieces.Add(text[start..opportunity.Index]);
            start = opportunity.Index;
        }

        Assert.Equal(expected, pieces);
    }

    [Fact]
    [Spec("TXT-001/R2")]
    public void HardLineBreaks_AreMandatory()
    {
        var mandatory = LineBreaker.Opportunities("a b\r\nc\u2028d\ne")
            .Where(static o => o.IsMandatory)
            .Select(static o => o.Index);

        // After CR LF, after U+2028, after LF and at the end of the text.
        Assert.Equal([5, 7, 9, 10], mandatory);
    }

    [Fact]
    [Spec("TXT-001/R2")]
    public void EmptyText_HasNoOpportunities() => Assert.Empty(LineBreaker.Opportunities(string.Empty));
}
