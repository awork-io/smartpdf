using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SmartPdf.Tests.Content;

/// <summary>Test-side reader for the bfchar and bfrange blocks of a ToUnicode CMap.</summary>
internal static partial class ToUnicodeMap
{
    internal static Dictionary<int, string> Parse(byte[] cmap)
    {
        var map = new Dictionary<int, string>();
        foreach (Match block in Block().Matches(Encoding.ASCII.GetString(cmap)))
        {
            var tokens = Hex().Matches(block.Groups["body"].Value).Select(static m => m.Groups[1].Value).ToArray();
            var isRange = block.Groups["kind"].Value == "range";
            var width = isRange ? 3 : 2;
            Assert(int.Parse(block.Groups["count"].Value, CultureInfo.InvariantCulture) == tokens.Length / width, "entry count");
            Assert(tokens.Length / width <= 100, "block larger than 100 entries");

            for (var i = 0; i < tokens.Length; i += width)
            {
                var low = Convert.ToInt32(tokens[i], 16);
                var high = isRange ? Convert.ToInt32(tokens[i + 1], 16) : low;
                var target = Convert.FromHexString(tokens[i + width - 1]);
                Assert(low >> 8 == high >> 8, "range crosses a source byte boundary");
                Assert(target[^1] + (high - low) <= 0xFF, "range overflows the last target byte");
                for (var code = low; code <= high; code++)
                {
                    var bytes = (byte[])target.Clone();
                    bytes[^1] += (byte)(code - low);
                    map.Add(code, Encoding.BigEndianUnicode.GetString(bytes));
                }
            }
        }

        return map;
    }

    private static void Assert(bool condition, string message) => Xunit.Assert.True(condition, message);

    [GeneratedRegex(@"(?<count>\d+) beginbf(?<kind>char|range)\n(?<body>.*?)endbf\k<kind>", RegexOptions.Singleline)]
    private static partial Regex Block();

    [GeneratedRegex("<([0-9A-F]+)>")]
    private static partial Regex Hex();
}
