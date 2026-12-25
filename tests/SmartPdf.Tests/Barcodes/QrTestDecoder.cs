using System.Globalization;
using System.Text;
using SmartPdf.Barcodes;
using Xunit;

namespace SmartPdf.Tests.Barcodes;

/// <summary>
/// Reads a QR code back as a scanner would, after locating it: function patterns, format and version information,
/// unmasking, de-interleaving, Reed-Solomon check and the bit stream. It shares no code and no formulas with the
/// encoder; the tables are those of ISO/IEC 18004.
/// </summary>
internal static class QrTestDecoder
{
    private const string Alphanumeric = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    // ISO/IEC 18004 table 9: error correction codewords per block and number of blocks, for L, M, Q and H.
    private static readonly string[] Blocks =
    [
        "7x1 10x1 13x1 17x1", "10x1 16x1 22x1 28x1", "15x1 26x1 18x2 22x2", "20x1 18x2 26x2 16x4",
        "26x1 24x2 18x4 22x4", "18x2 16x4 24x4 28x4", "20x2 18x4 18x6 26x5", "24x2 22x4 22x6 26x6",
        "30x2 22x5 20x8 24x8", "18x4 26x5 24x8 28x8", "20x4 30x5 28x8 24x11", "24x4 22x8 26x10 28x11",
        "26x4 22x9 24x12 22x16", "30x4 24x9 20x16 24x16", "22x6 24x10 30x12 24x18", "24x6 28x10 24x17 30x16",
        "28x6 28x11 28x16 28x19", "30x6 26x13 28x18 28x21", "28x7 26x14 26x21 26x25", "28x8 26x16 30x20 28x25",
        "28x8 26x17 28x23 30x25", "28x9 28x17 30x23 24x34", "30x9 28x18 30x25 30x30", "30x10 28x20 30x27 30x32",
        "26x12 28x21 30x29 30x35", "28x12 28x23 28x34 30x37", "30x12 28x25 30x34 30x40", "30x13 28x26 30x35 30x42",
        "30x14 28x28 30x38 30x45", "30x15 28x29 30x40 30x48", "30x16 28x31 30x43 30x51", "30x17 28x33 30x45 30x54",
        "30x18 28x35 30x48 30x57", "30x19 28x37 30x51 30x60", "30x19 28x38 30x53 30x63", "30x20 28x40 30x56 30x66",
        "30x21 28x43 30x59 30x70", "30x22 28x45 30x62 30x74", "30x24 28x47 30x65 30x77", "30x25 28x49 30x68 30x81",
    ];

    // ISO/IEC 18004 annex E: centre coordinates of the alignment patterns.
    private static readonly string[] Alignments =
    [
        "", "6 18", "6 22", "6 26", "6 30", "6 34", "6 22 38", "6 24 42", "6 26 46", "6 28 50", "6 30 54", "6 32 58",
        "6 34 62", "6 26 46 66", "6 26 48 70", "6 26 50 74", "6 30 54 78", "6 30 56 82", "6 30 58 86", "6 34 62 90",
        "6 28 50 72 94", "6 26 50 74 98", "6 30 54 78 102", "6 28 54 80 106", "6 32 58 84 110", "6 30 58 86 114",
        "6 34 62 90 118", "6 26 50 74 98 122", "6 30 54 78 102 126", "6 26 52 78 104 130", "6 30 56 82 108 134",
        "6 34 60 86 112 138", "6 30 58 86 114 142", "6 34 62 90 118 146", "6 30 54 78 102 126 150",
        "6 24 50 76 102 128 154", "6 28 54 80 106 132 158", "6 32 58 84 110 136 162", "6 26 54 82 110 138 166",
        "6 30 58 86 114 142 170",
    ];

    internal static string Decode(QrMatrix matrix)
    {
        var size = matrix.Size;
        var version = (size - 17) / 4;
        Assert.Equal(17 + (4 * version), size);
        Assert.Equal(matrix.Version, version);

        var (level, mask) = Format(matrix);
        Assert.Equal((matrix.ErrorCorrection, matrix.Mask), (level, mask));
        AssertVersionInformation(matrix, version);
        var functions = AssertFunctionPatterns(matrix, version);

        var bits = new List<bool>();
        for (var right = size - 1; right >= 1; right -= 2)
        {
            right = right == 6 ? 5 : right;
            var upward = ((right + 1) & 2) == 0;
            for (var step = 0; step < size; step++)
            {
                var row = upward ? size - 1 - step : step;
                for (var column = right; column >= right - 1; column--)
                {
                    if (!functions[row, column])
                    {
                        bits.Add(matrix[row, column] ^ Masked(mask, row, column));
                    }
                }
            }
        }

        var codewords = new byte[bits.Count / 8];
        for (var i = 0; i < codewords.Length * 8; i++)
        {
            codewords[i / 8] |= (byte)((bits[i] ? 1 : 0) << (7 - (i % 8)));
        }

        return Parse(Correct(codewords, version, (int)level), version);
    }

    /// <summary>The penalty of ISO/IEC 18004 §7.8.3 that the symbol would have with a mask.</summary>
    internal static int Penalty(QrMatrix matrix, int mask)
    {
        var size = matrix.Size;
        var functions = AssertFunctionPatterns(matrix, matrix.Version);
        var modules = new bool[size, size];
        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                modules[row, column] = functions[row, column]
                    ? matrix[row, column]
                    : matrix[row, column] ^ Masked(matrix.Mask, row, column) ^ Masked(mask, row, column);
            }
        }

        var format = FormatBits((int)matrix.ErrorCorrection, mask);
        foreach (var (row, column, bit) in FormatPositions(size))
        {
            modules[row, column] = ((format >> bit) & 1) != 0;
        }

        var penalty = 0;
        var dark = 0;
        for (var i = 0; i < size; i++)
        {
            foreach (var vertical in new[] { false, true })
            {
                var line = string.Concat(Enumerable.Range(0, size)
                    .Select(j => (vertical ? modules[j, i] : modules[i, j]) ? '1' : '0'));
                var run = 1;
                for (var j = 1; j <= size; j++)
                {
                    if (j < size && line[j] == line[j - 1])
                    {
                        run++;
                        continue;
                    }

                    penalty += run >= 5 ? run - 2 : 0;
                    run = 1;
                }

                var padded = "0000" + line + "0000";
                for (var j = 4; j + 7 <= size + 4; j++)
                {
                    if (padded.AsSpan(j, 7).SequenceEqual("1011101")
                        && (padded.AsSpan(j - 4, 4).SequenceEqual("0000") || padded.AsSpan(j + 7, 4).SequenceEqual("0000")))
                    {
                        penalty += 40;
                    }
                }
            }

            for (var j = 0; j < size; j++)
            {
                dark += modules[i, j] ? 1 : 0;
                if (i + 1 < size && j + 1 < size && modules[i, j] == modules[i, j + 1]
                    && modules[i, j] == modules[i + 1, j] && modules[i, j] == modules[i + 1, j + 1])
                {
                    penalty += 3;
                }
            }
        }

        var deviation = Math.Abs((dark * 100.0 / (size * size)) - 50);
        return penalty + (10 * (int)(deviation / 5));
    }

    private static bool Masked(int mask, int row, int column) => mask switch
    {
        0 => (row + column) % 2 == 0,
        1 => row % 2 == 0,
        2 => column % 3 == 0,
        3 => (row + column) % 3 == 0,
        4 => ((row / 2) + (column / 3)) % 2 == 0,
        5 => ((row * column) % 2) + ((row * column) % 3) == 0,
        6 => (((row * column) % 2) + ((row * column) % 3)) % 2 == 0,
        _ => (((row + column) % 2) + ((row * column) % 3)) % 2 == 0,
    };

    // Both copies of the 15 format bits, as (row, column, bit).
    private static IEnumerable<(int Row, int Column, int Bit)> FormatPositions(int size)
    {
        int[] firstRows = [0, 1, 2, 3, 4, 5, 7, 8, 8, 8, 8, 8, 8, 8, 8];
        int[] firstColumns = [8, 8, 8, 8, 8, 8, 8, 8, 7, 5, 4, 3, 2, 1, 0];
        for (var bit = 0; bit < 15; bit++)
        {
            yield return (firstRows[bit], firstColumns[bit], bit);
            yield return bit < 8 ? (8, size - 1 - bit, bit) : (size - 15 + bit, 8, bit);
        }
    }

    private static int FormatBits(int level, int mask)
    {
        // The level indicators are not in the order of the levels: L 01, M 00, Q 11, H 10.
        var data = ((level ^ 1) << 3) | mask;
        return ((data << 10) | Remainder(data << 10, 0x537, 10)) ^ 0x5412;
    }

    private static int Remainder(int value, int generator, int degree)
    {
        for (var bit = 30; bit >= degree; bit--)
        {
            if (((value >> bit) & 1) != 0)
            {
                value ^= generator << (bit - degree);
            }
        }

        return value;
    }

    private static (QrErrorCorrection Level, int Mask) Format(QrMatrix matrix)
    {
        var copies = new int[2];
        var index = 0;
        foreach (var (row, column, bit) in FormatPositions(matrix.Size))
        {
            copies[index++ % 2] |= (matrix[row, column] ? 1 : 0) << bit;
        }

        Assert.Equal(copies[0], copies[1]);
        for (var level = 0; level < 4; level++)
        {
            for (var mask = 0; mask < 8; mask++)
            {
                if (FormatBits(level, mask) == copies[0])
                {
                    return ((QrErrorCorrection)level, mask);
                }
            }
        }

        throw new InvalidOperationException("The format information is not a code word.");
    }

    private static void AssertVersionInformation(QrMatrix matrix, int version)
    {
        if (version < 7)
        {
            return;
        }

        var expected = (version << 12) | Remainder(version << 12, 0x1F25, 12);
        for (var bit = 0; bit < 18; bit++)
        {
            var dark = ((expected >> bit) & 1) != 0;
            Assert.Equal(dark, matrix[bit / 3, matrix.Size - 11 + (bit % 3)]);
            Assert.Equal(dark, matrix[matrix.Size - 11 + (bit % 3), bit / 3]);
        }
    }

    // Checks finder, separator, timing and alignment patterns and the dark module, and returns every function module.
    private static bool[,] AssertFunctionPatterns(QrMatrix matrix, int version)
    {
        var size = matrix.Size;
        var functions = new bool[size, size];

        void Expect(int row, int column, bool dark)
        {
            Assert.True(matrix[row, column] == dark, $"Module ({row}, {column}) of version {version} should be {(dark ? "dark" : "light")}.");
            functions[row, column] = true;
        }

        void Reserve(int row, int column, int rows, int columns)
        {
            for (var r = row; r < row + rows; r++)
            {
                for (var c = column; c < column + columns; c++)
                {
                    functions[r, c] = true;
                }
            }
        }

        foreach (var (top, left) in new[] { (0, 0), (0, size - 7), (size - 7, 0) })
        {
            for (var row = -1; row <= 7; row++)
            {
                for (var column = -1; column <= 7; column++)
                {
                    var (r, c) = (top + row, left + column);
                    if (r >= 0 && r < size && c >= 0 && c < size)
                    {
                        var ring = Math.Max(Math.Abs(row - 3), Math.Abs(column - 3));
                        Expect(r, c, ring is <= 1 or 3);
                    }
                }
            }
        }

        for (var i = 8; i < size - 8; i++)
        {
            Expect(6, i, i % 2 == 0);
            Expect(i, 6, i % 2 == 0);
        }

        var centres = Alignments[version - 1].Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(static c => int.Parse(c, CultureInfo.InvariantCulture))
            .ToArray();
        foreach (var row in centres)
        {
            foreach (var column in centres)
            {
                if ((row == 6 && (column == 6 || column == size - 7)) || (column == 6 && row == size - 7))
                {
                    continue;
                }

                for (var y = -2; y <= 2; y++)
                {
                    for (var x = -2; x <= 2; x++)
                    {
                        Expect(row + y, column + x, Math.Max(Math.Abs(x), Math.Abs(y)) != 1);
                    }
                }
            }
        }

        Expect(size - 8, 8, true);
        Reserve(0, 8, 9, 1);
        Reserve(8, 0, 1, 9);
        Reserve(8, size - 8, 1, 8);
        Reserve(size - 7, 8, 7, 1);
        if (version >= 7)
        {
            Reserve(0, size - 11, 6, 3);
            Reserve(size - 11, 0, 3, 6);
        }

        return functions;
    }

    // De-interleaves the blocks, checks that every block is a Reed-Solomon code word and returns the data codewords.
    private static byte[] Correct(byte[] codewords, int version, int level)
    {
        var parts = Blocks[version - 1].Split(' ')[level].Split('x');
        var ecc = int.Parse(parts[0], CultureInfo.InvariantCulture);
        var count = int.Parse(parts[1], CultureInfo.InvariantCulture);
        var dataLength = codewords.Length - (ecc * count);
        var shortLength = dataLength / count;
        var longBlocks = dataLength % count;

        var blocks = Enumerable.Range(0, count)
            .Select(i => new byte[shortLength + (i >= count - longBlocks ? 1 : 0) + ecc])
            .ToArray();
        var next = 0;
        for (var i = 0; i <= shortLength; i++)
        {
            foreach (var block in blocks.Where(block => i < block.Length - ecc))
            {
                block[i] = codewords[next++];
            }
        }

        for (var i = 0; i < ecc; i++)
        {
            foreach (var block in blocks)
            {
                block[block.Length - ecc + i] = codewords[next++];
            }
        }

        var exponent = new int[255];
        var logarithm = new int[256];
        for (int i = 0, value = 1; i < 255; i++)
        {
            exponent[i] = value;
            logarithm[value] = i;
            value <<= 1;
            value ^= value >= 256 ? 0x11D : 0;
        }

        foreach (var block in blocks)
        {
            for (var root = 0; root < ecc; root++)
            {
                var syndrome = 0;
                foreach (var codeword in block)
                {
                    syndrome = (syndrome == 0 ? 0 : exponent[(logarithm[syndrome] + root) % 255]) ^ codeword;
                }

                Assert.True(syndrome == 0, $"A block of version {version} is not a Reed-Solomon code word.");
            }
        }

        return [.. blocks.SelectMany(block => block.Take(block.Length - ecc))];
    }

    private static string Parse(byte[] data, int version)
    {
        var position = 0;
        int Read(int length)
        {
            var value = 0;
            for (var i = 0; i < length; i++, position++)
            {
                value = (value << 1) | ((data[position / 8] >> (7 - (position % 8))) & 1);
            }

            return value;
        }

        var mode = Read(4);
        var group = version <= 9 ? 0 : version <= 26 ? 1 : 2;
        var count = Read(mode switch
        {
            1 => 10 + (2 * group),
            2 => 9 + (2 * group),
            4 => group == 0 ? 8 : 16,
            _ => throw new InvalidOperationException($"Unexpected mode {mode}."),
        });

        var text = new StringBuilder();
        if (mode == 1)
        {
            for (var left = count; left > 0; left -= 3)
            {
                var digits = Math.Min(left, 3);
                text.Append(Read((digits * 3) + 1).ToString(new string('0', digits), CultureInfo.InvariantCulture));
            }
        }
        else if (mode == 2)
        {
            for (var left = count; left > 1; left -= 2)
            {
                var pair = Read(11);
                text.Append(Alphanumeric[pair / 45]).Append(Alphanumeric[pair % 45]);
            }

            if (count % 2 == 1)
            {
                text.Append(Alphanumeric[Read(6)]);
            }
        }
        else
        {
            var bytes = new byte[count];
            for (var i = 0; i < count; i++)
            {
                bytes[i] = (byte)Read(8);
            }

            text.Append(Encoding.UTF8.GetString(bytes));
        }

        // Terminator, zeros to the byte boundary, then 0xEC and 0x11 in turn.
        Assert.Equal(0, Read(Math.Min(4, (data.Length * 8) - position)));
        Assert.Equal(0, Read((8 - (position % 8)) % 8));
        for (var pad = 0xEC; position < data.Length * 8; pad ^= 0xEC ^ 0x11)
        {
            Assert.Equal(pad, Read(8));
        }

        return text.ToString();
    }
}
