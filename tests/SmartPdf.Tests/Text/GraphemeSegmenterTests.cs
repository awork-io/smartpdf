using SmartPdf.Core.Text;
using Xunit;

namespace SmartPdf.Tests.Text;

public sealed class GraphemeSegmenterTests
{
    [Fact]
    [Spec("TXT-001/R1")]
    public void OfficialGraphemeBreakTest_Passes()
    {
        var failures = UnicodeTestFile.Failures("GraphemeBreakTest.txt", GraphemeSegmenter.Boundaries, out var count);

        Assert.True(count > 700, $"Only {count} cases read.");
        Assert.True(failures.Count == 0, $"{failures.Count} of {count} failed:\n{string.Join('\n', failures.Take(10))}");
    }

    [Theory]
    [InlineData("e\u0301a", new[] { "e\u0301", "a" })] // combining mark
    [InlineData("a\r\nb", new[] { "a", "\r\n", "b" })]
    [InlineData("🇩🇪🇫🇷🇮", new[] { "🇩🇪", "🇫🇷", "🇮" })] // regional indicator pairs
    [InlineData("👨‍👩‍👧x", new[] { "👨‍👩‍👧", "x" })] // emoji ZWJ sequence
    [InlineData("👍🏽!", new[] { "👍🏽", "!" })] // emoji modifier
    [InlineData("क्षि", new[] { "क्षि" })] // Indic conjunct with vowel sign
    [InlineData("", new string[0])]
    [Spec("TXT-001/R1")]
    public void Clusters_AreUserPerceivedCharacters(string text, string[] expected)
    {
        var start = 0;
        var clusters = new List<string>();
        foreach (var end in GraphemeSegmenter.Boundaries(text))
        {
            clusters.Add(text[start..end]);
            start = end;
        }

        Assert.Equal(expected, clusters);
    }

    [Fact]
    [Spec("TXT-001/R1")]
    public void UnpairedSurrogate_IsItsOwnCluster() => // Attribute arguments cannot carry one.
        Assert.Equal([1, 2], GraphemeSegmenter.Boundaries("\uD800a"));
}
