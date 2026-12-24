using System.Globalization;
using System.IO.Compression;
using System.Text;
using SmartPdf.Core.Text;

namespace SmartPdf.Tests.Text;

/// <summary>Reads the gzipped UAX #9 conformance files from <c>tests/fixtures/unicode</c>.</summary>
internal static class BidiTestFile
{
    // One representative code point for each Bidi_Class name that BidiTest.txt uses.
    private static readonly Dictionary<string, int> Samples = new(StringComparer.Ordinal)
    {
        ["L"] = 0x41,
        ["R"] = 0x5D0,
        ["AL"] = 0x627,
        ["EN"] = 0x30,
        ["ES"] = 0x2B,
        ["ET"] = 0x23,
        ["AN"] = 0x660,
        ["CS"] = 0x2C,
        ["NSM"] = 0x300,
        ["BN"] = 0xAD,
        ["B"] = 0x2029,
        ["S"] = 0x09,
        ["WS"] = 0x20,
        ["ON"] = 0x21,
        ["LRE"] = 0x202A,
        ["LRO"] = 0x202D,
        ["RLE"] = 0x202B,
        ["RLO"] = 0x202E,
        ["PDF"] = 0x202C,
        ["LRI"] = 0x2066,
        ["RLI"] = 0x2067,
        ["FSI"] = 0x2068,
        ["PDI"] = 0x2069,
    };

    /// <summary>Returns a message for every <c>BidiCharacterTest.txt</c> case that differs.</summary>
    internal static List<string> CharacterTestFailures(out int count)
    {
        var failures = new List<string>();
        count = 0;
        foreach (var (number, line) in Lines("BidiCharacterTest.txt.gz"))
        {
            // code points; paragraph direction (0 LTR, 1 RTL, 2 auto); paragraph level; levels; visual order
            var fields = line.Split(';');
            var text = Text(fields[0].Split(' ').Select(static c => int.Parse(c, NumberStyles.HexNumber, CultureInfo.InvariantCulture)));
            TextDirection? direction = fields[1] switch
            {
                "0" => TextDirection.LeftToRight,
                "1" => TextDirection.RightToLeft,
                _ => null,
            };

            count++;
            var (paragraphLevel, levels, order) = Resolve(text, direction, fields[3].Split(' '));
            var actual = $"{paragraphLevel};{levels};{order}";
            var expected = $"{fields[2]};{fields[3]};{fields[4]}";
            if (actual != expected)
            {
                failures.Add($"BidiCharacterTest.txt:{number}: expected {expected}, got {actual}");
            }
        }

        return failures;
    }

    /// <summary>Returns a message for every <c>BidiTest.txt</c> case that differs.</summary>
    internal static List<string> ClassTestFailures(out int count)
    {
        var failures = new List<string>();
        count = 0;
        string[] levels = [];
        var order = string.Empty;
        foreach (var (number, line) in Lines("BidiTest.txt.gz"))
        {
            if (line.StartsWith("@Levels:", StringComparison.Ordinal))
            {
                levels = line["@Levels:".Length..].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                continue;
            }

            if (line.StartsWith("@Reorder:", StringComparison.Ordinal))
            {
                order = string.Join(' ', line["@Reorder:".Length..].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries));
                continue;
            }

            if (line.StartsWith('@'))
            {
                continue;
            }

            // classes; bitset of paragraph directions: 1 auto, 2 LTR, 4 RTL
            var fields = line.Split(';');
            var text = Text(fields[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static c => Samples[c]));
            var directions = int.Parse(fields[1], CultureInfo.InvariantCulture);
            foreach (var (bit, direction) in new (int, TextDirection?)[] { (1, null), (2, TextDirection.LeftToRight), (4, TextDirection.RightToLeft) })
            {
                if ((directions & bit) == 0)
                {
                    continue;
                }

                count++;
                var (_, actualLevels, actualOrder) = Resolve(text, direction, levels);
                if (actualLevels != string.Join(' ', levels) || actualOrder != order)
                {
                    failures.Add($"BidiTest.txt:{number} ({direction?.ToString() ?? "auto"}): expected {string.Join(' ', levels)};{order}, got {actualLevels};{actualOrder}");
                }
            }
        }

        return failures;
    }

    // Levels and visual order in code point indices; characters removed by rule X9 show as "x" and are left out.
    private static (int ParagraphLevel, string Levels, string Order) Resolve(string text, TextDirection? direction, string[] expectedLevels)
    {
        var paragraph = BidiAlgorithm.Analyze(text, direction);
        var codePointAt = new int[text.Length];
        var starts = new List<int>(text.Length);
        for (var index = 0; index < text.Length;)
        {
            var length = char.IsSurrogatePair(text, index) ? 2 : 1;
            for (var i = 0; i < length; i++)
            {
                codePointAt[index + i] = starts.Count;
            }

            starts.Add(index);
            index += length;
        }

        // A line ends at a paragraph separator, so each test case is one line. The expected levels include
        // rule L1, so they are read from the runs.
        var lineLevels = new int[starts.Count];
        var order = new List<int>(starts.Count);
        foreach (var run in paragraph.GetVisualRuns())
        {
            var indices = Enumerable.Range(run.Start, run.Length).Select(i => codePointAt[i]).Distinct().ToList();
            indices.ForEach(i => lineLevels[i] = run.Level);
            if (run.Direction == TextDirection.RightToLeft)
            {
                indices.Reverse();
            }

            order.AddRange(indices);
        }

        var levels = lineLevels.Select((level, i) => expectedLevels[i] == "x" ? "x" : level.ToString(CultureInfo.InvariantCulture));

        return (paragraph.ParagraphLevel, string.Join(' ', levels), string.Join(' ', order.Where(i => expectedLevels[i] != "x")));
    }

    private static string Text(IEnumerable<int> codePoints)
    {
        var text = new StringBuilder();
        foreach (var codePoint in codePoints)
        {
            text.Append(char.ConvertFromUtf32(codePoint));
        }

        return text.ToString();
    }

    private static IEnumerable<(int Number, string Line)> Lines(string fileName)
    {
        var path = Path.Combine(RepositoryLayout.Root, "tests", "fixtures", "unicode", fileName);
        using var reader = new StreamReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress), Encoding.UTF8);
        var number = 0;
        while (reader.ReadLine() is { } line)
        {
            number++;
            var content = line.Split('#')[0].Trim();
            if (content.Length > 0)
            {
                yield return (number, content);
            }
        }
    }
}
