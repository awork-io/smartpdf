namespace SmartPdf.Barcodes;

/// <summary>How the codewords of each version and level are split into Reed-Solomon blocks (ISO/IEC 18004 table 9).</summary>
internal static class QrBlocks
{
    // Indexed by level (L, M, Q, H) and by version - 1.
    private static readonly byte[][] ErrorCorrectionPerBlock =
    [
        [7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28],
        [13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
    ];

    private static readonly byte[][] BlockCounts =
    [
        [1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25],
        [1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49],
        [1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68],
        [1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81],
    ];

    /// <summary>The number of data codewords of a symbol.</summary>
    internal static int DataCodewords(int version, QrErrorCorrection level) =>
        Codewords(version) - (ErrorCorrectionPerBlock[(int)level][version - 1] * BlockCounts[(int)level][version - 1]);

    /// <summary>
    /// Splits the data into blocks, adds the error correction codewords of each and interleaves the blocks. The blocks
    /// at the end hold one data codeword more than those at the start.
    /// </summary>
    internal static byte[] AddErrorCorrection(byte[] data, int version, QrErrorCorrection level)
    {
        var count = BlockCounts[(int)level][version - 1];
        var shortLength = data.Length / count;
        var shortBlocks = count - (data.Length % count);
        var generator = ReedSolomon.Generator(ErrorCorrectionPerBlock[(int)level][version - 1]);

        var blocks = new (byte[] Data, byte[] Correction)[count];
        for (int i = 0, start = 0; i < count; i++)
        {
            var length = shortLength + (i < shortBlocks ? 0 : 1);
            var block = data[start..(start + length)];
            blocks[i] = (block, ReedSolomon.Remainder(block, generator));
            start += length;
        }

        var result = new List<byte>(Codewords(version));
        for (var i = 0; i <= shortLength; i++)
        {
            foreach (var (block, _) in blocks)
            {
                if (i < block.Length)
                {
                    result.Add(block[i]);
                }
            }
        }

        for (var i = 0; i < generator.Length; i++)
        {
            foreach (var (_, correction) in blocks)
            {
                result.Add(correction[i]);
            }
        }

        return [.. result];
    }

    // All modules less the function patterns, format and version information, in bytes.
    private static int Codewords(int version)
    {
        var modules = (((16 * version) + 128) * version) + 64;
        if (version >= 2)
        {
            var alignments = (version / 7) + 2;
            modules -= (((25 * alignments) - 10) * alignments) - 55;
        }

        return (version >= 7 ? modules - 36 : modules) / 8;
    }
}
