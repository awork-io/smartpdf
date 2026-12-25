using SmartPdf.Barcodes;
using SmartPdf.Core.Diagnostics;
using Xunit;

namespace SmartPdf.Tests.Barcodes;

public sealed class QrCodeTests
{
    // The input of ISO/IEC 18004 annex I, version 1-M. segno, an independent encoder, draws the same modules with mask 2.
    [Fact]
    [Spec("BAR-001/R1")]
    public void Matrix_IsTheKnownSymbol()
    {
        var matrix = QrCode.Encode("01234567");

        var rows = Enumerable.Range(0, matrix.Size)
            .Select(row => string.Concat(Enumerable.Range(0, matrix.Size).Select(column => matrix[row, column] ? '#' : '.')));

        Assert.Equal(2, matrix.Mask);
        Assert.Equal(
            [
                "#######..#.##.#######",
                "#.....#..####.#.....#",
                "#.###.#.#.....#.###.#",
                "#.###.#.##....#.###.#",
                "#.###.#.#.###.#.###.#",
                "#.....#.#...#.#.....#",
                "#######.#.#.#.#######",
                "........#..##........",
                "#.#####..#..#.#####..",
                "...#.#.##.#.#..#.##..",
                "..#...##.#.#.#..#####",
                "....#....#.....####..",
                "...######..#.#..#....",
                "........#.#####..##..",
                "#######..##.#.##.....",
                "#.....#.#.#####...#.#",
                "#.###.#.#...#..#.##..",
                "#.###.#.##..#..#.....",
                "#.###.#.#.##.#..#.#..",
                "#.....#........##.##.",
                "#######.####.#..#.#..",
            ],
            rows);
    }

    [Theory]
    [Spec("BAR-001/R1")]
    [InlineData("0")]
    [InlineData("12")]
    [InlineData("8675309")]
    [InlineData("HELLO WORLD")]
    [InlineData("HTTPS://EXAMPLE.COM/A-B.C?")]
    [InlineData("https://example.com/invoices/2026-001?pay=true")]
    [InlineData("Grüße aus Köln — 你好 🚀")]
    [InlineData("line one\nline two")]
    public void Text_DecodesBackAtEveryLevel(string text)
    {
        foreach (var level in Enum.GetValues<QrErrorCorrection>())
        {
            var matrix = QrCode.Encode(text, level);

            Assert.Equal(level, matrix.ErrorCorrection);
            Assert.Equal(text, QrTestDecoder.Decode(matrix));
        }
    }

    // ISO/IEC 18004 table 7: the characters that fit a version, in numeric, alphanumeric and byte mode.
    [Theory]
    [Spec("BAR-001/R1")]
    [InlineData(1, QrErrorCorrection.L, 41, 25, 17)]
    [InlineData(1, QrErrorCorrection.M, 34, 20, 14)]
    [InlineData(1, QrErrorCorrection.Q, 27, 16, 11)]
    [InlineData(1, QrErrorCorrection.H, 17, 10, 7)]
    [InlineData(9, QrErrorCorrection.L, 552, 335, 230)]
    [InlineData(10, QrErrorCorrection.L, 652, 395, 271)]
    [InlineData(10, QrErrorCorrection.M, 513, 311, 213)]
    [InlineData(13, QrErrorCorrection.M, 796, 483, 331)]
    [InlineData(26, QrErrorCorrection.H, 1425, 864, 593)]
    [InlineData(27, QrErrorCorrection.Q, 1933, 1172, 805)]
    [InlineData(40, QrErrorCorrection.L, 7089, 4296, 2953)]
    [InlineData(40, QrErrorCorrection.M, 5596, 3391, 2331)]
    [InlineData(40, QrErrorCorrection.Q, 3993, 2420, 1663)]
    [InlineData(40, QrErrorCorrection.H, 3057, 1852, 1273)]
    public void Version_IsTheSmallestThatHoldsTheText(int version, QrErrorCorrection level, int digits, int letters, int bytes)
    {
        foreach (var (character, capacity) in new[] { ('7', digits), ('A', letters), ('a', bytes) })
        {
            var text = new string(character, capacity);

            var full = QrCode.Encode(text, level);

            Assert.Equal(version, full.Version);
            Assert.Equal(text, QrTestDecoder.Decode(full));
            if (version < 40)
            {
                Assert.Equal(version + 1, QrCode.Encode(text + character, level).Version);
            }
            else
            {
                Assert.False(QrCode.TryEncode(text + character, level, out var matrix, out var error));
                Assert.Null(matrix);
                Assert.Equal("SPDF-BAR-001", error.Code);
            }
        }
    }

    [Fact]
    [Spec("BAR-001/R1")]
    public void EveryVersionAndLevel_IsAReadableSymbol()
    {
        var versions = new HashSet<(int, QrErrorCorrection)>();
        foreach (var level in Enum.GetValues<QrErrorCorrection>())
        {
            for (var length = 1; versions.Count(v => v.Item2 == level) < 40;)
            {
                var text = new string('b', length);
                var matrix = QrCode.Encode(text, level);
                if (versions.Add((matrix.Version, level)))
                {
                    Assert.Equal(17 + (4 * matrix.Version), matrix.Size);
                    Assert.Equal(text, QrTestDecoder.Decode(matrix));
                }

                length += matrix.Version < 10 ? 1 : 10;
            }
        }

        Assert.Equal(160, versions.Count);
    }

    [Fact]
    [Spec("BAR-001/R1")]
    public void Mask_HasTheLowestPenaltyOfAllEight()
    {
        var chosen = new HashSet<int>();
        for (var i = 0; i < 40; i++)
        {
            var matrix = QrCode.Encode($"https://example.com/{i * 7919}/{new string('x', i)}");

            var penalties = Enumerable.Range(0, 8).Select(mask => QrTestDecoder.Penalty(matrix, mask)).ToArray();

            Assert.Equal(Array.IndexOf(penalties, penalties.Min()), matrix.Mask);
            chosen.Add(matrix.Mask);
        }

        Assert.True(chosen.Count >= 4, $"Only the masks {string.Join(", ", chosen)} were chosen.");
    }

    [Fact]
    [Spec("BAR-001/R1")]
    public void Level_IsMediumByDefault() => Assert.Equal(QrErrorCorrection.M, QrCode.Encode("x").ErrorCorrection);

    [Fact]
    [Spec("BAR-001/R1")]
    public void TextThatCannotBeEncoded_IsADiagnostic()
    {
        // Built here: attribute arguments cannot hold half of a surrogate pair.
        AssertRefused(string.Empty);
        AssertRefused("half a surrogate " + (char)0xD83D);
    }

    private static void AssertRefused(string text)
    {
        Assert.False(QrCode.TryEncode(text, QrErrorCorrection.M, out var matrix, out var error));

        Assert.Null(matrix);
        Assert.Equal(("SPDF-BAR-001", DiagnosticSeverity.Error, "BAR-001/R1"), (error.Code, error.Severity, error.RequirementId));
        Assert.Equal(error.Message, Assert.Throws<ArgumentException>(() => QrCode.Encode(text)).Message.Split(" (Parameter")[0]);
    }

    [Fact]
    [Spec("BAR-001/R1")]
    public void ProgrammingErrors_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => QrCode.Encode(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => QrCode.Encode("x", (QrErrorCorrection)4));
        var matrix = QrCode.Encode("x");
        Assert.Throws<ArgumentOutOfRangeException>(() => matrix[-1, 0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => matrix[0, matrix.Size]);
    }
}
