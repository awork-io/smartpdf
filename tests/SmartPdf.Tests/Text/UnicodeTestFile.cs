using System.Globalization;
using System.Text;

namespace SmartPdf.Tests.Text;

/// <summary>Reads the official UAX #14 and #29 test files from <c>tests/fixtures/unicode</c>.</summary>
internal static class UnicodeTestFile
{
    /// <summary>
    /// Each case is a line such as <c>÷ 0061 × 0308 ÷</c>: <c>÷</c> marks a break and <c>×</c> marks none.
    /// Breaks are UTF-16 indexes and leave out the start of the text.
    /// </summary>
    internal static IEnumerable<(int Line, string Text, int[] Breaks)> Cases(string fileName)
    {
        var path = Path.Combine(RepositoryLayout.Root, "tests", "fixtures", "unicode", fileName);
        var number = 0;
        foreach (var line in File.ReadLines(path))
        {
            number++;
            var tokens = line.Split('#')[0].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                continue;
            }

            var text = new StringBuilder();
            var breaks = new List<int>();
            foreach (var token in tokens)
            {
                if (token is "÷")
                {
                    if (text.Length > 0)
                    {
                        breaks.Add(text.Length);
                    }
                }
                else if (token is not "×")
                {
                    var codePoint = int.Parse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    text.Append(codePoint <= char.MaxValue ? ((char)codePoint).ToString() : char.ConvertFromUtf32(codePoint));
                }
            }

            yield return (number, text.ToString(), [.. breaks]);
        }
    }

    /// <summary>Returns a message for every case whose breaks differ.</summary>
    internal static List<string> Failures(string fileName, Func<string, IEnumerable<int>> breaks, out int count)
    {
        var failures = new List<string>();
        count = 0;
        foreach (var (line, text, expected) in Cases(fileName))
        {
            count++;
            var actual = breaks(text).ToArray();
            if (!actual.SequenceEqual(expected))
            {
                failures.Add($"{fileName}:{line}: expected [{string.Join(',', expected)}], got [{string.Join(',', actual)}]");
            }
        }

        return failures;
    }
}
