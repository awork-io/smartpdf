namespace SmartPdf.Barcodes;

/// <summary>Reed-Solomon error correction over GF(256) with the polynomial x⁸ + x⁴ + x³ + x² + 1, as QR codes use it.</summary>
internal static class ReedSolomon
{
    /// <summary>
    /// The coefficients of (x - α⁰)(x - α¹)…(x - α^(degree-1)) below the leading one, highest power first.
    /// </summary>
    internal static byte[] Generator(int degree)
    {
        var coefficients = new byte[degree];
        coefficients[^1] = 1;
        byte root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                coefficients[j] = Multiply(coefficients[j], root);
                if (j + 1 < degree)
                {
                    coefficients[j] ^= coefficients[j + 1];
                }
            }

            root = Multiply(root, 2);
        }

        return coefficients;
    }

    /// <summary>The error correction codewords of a block: the remainder of the data divided by the generator.</summary>
    internal static byte[] Remainder(ReadOnlySpan<byte> data, ReadOnlySpan<byte> generator)
    {
        var remainder = new byte[generator.Length];
        foreach (var codeword in data)
        {
            var factor = (byte)(codeword ^ remainder[0]);
            remainder.AsSpan(1).CopyTo(remainder);
            remainder[^1] = 0;
            for (var i = 0; i < remainder.Length; i++)
            {
                remainder[i] ^= Multiply(generator[i], factor);
            }
        }

        return remainder;
    }

    private static byte Multiply(byte x, byte y)
    {
        var product = 0;
        for (var bit = 7; bit >= 0; bit--)
        {
            product = (product << 1) ^ ((product >> 7) * 0x11D);
            product ^= ((y >> bit) & 1) * x;
        }

        return (byte)product;
    }
}
