using System.Buffers.Binary;

namespace SmartPdf.Core.Imaging;

/// <summary>The IHDR chunk of a PNG.</summary>
internal readonly record struct PngHeader(int Width, int Height, int BitDepth, int ColorType, bool IsInterlaced)
{
    private const int MaximumDecodedLength = 256 * 1024 * 1024;

    internal bool IsIndexed => ColorType == 3;

    internal bool HasAlphaChannel => ColorType is 4 or 6;

    /// <summary>Gets the number of samples per pixel in the file.</summary>
    internal int Channels => ColorType switch
    {
        2 => 3,
        4 => 2,
        6 => 4,
        _ => 1,
    };

    internal ImageColorSpace ColorSpace => ColorType is 0 or 4 ? ImageColorSpace.Gray : ImageColorSpace.Rgb;

    /// <summary>Gets the bytes of a row of <paramref name="width"/> pixels, without the filter byte.</summary>
    internal int RowLength(int width) => (int)(((long)width * Channels * BitDepth + 7) / 8);

    internal static PngHeader Read(ReadOnlySpan<byte> chunk)
    {
        if (chunk.Length != 13 || chunk[10] != 0 || chunk[11] != 0 || chunk[12] > 1)
        {
            throw new InvalidDataException("The PNG has an invalid or unsupported IHDR chunk.");
        }

        var width = BinaryPrimitives.ReadInt32BigEndian(chunk);
        var height = BinaryPrimitives.ReadInt32BigEndian(chunk[4..]);
        if (width <= 0 || height <= 0)
        {
            throw new InvalidDataException("The PNG has an invalid size.");
        }

        int depth = chunk[8];
        int colorType = chunk[9];
        var isValid = colorType switch
        {
            0 => depth is 1 or 2 or 4 or 8 or 16,
            3 => depth is 1 or 2 or 4 or 8,
            2 or 4 or 6 => depth is 8 or 16,
            _ => false,
        };
        if (!isValid)
        {
            throw new InvalidDataException($"The PNG has an invalid color type {colorType} and bit depth {depth}.");
        }

        var header = new PngHeader(width, height, depth, colorType, chunk[12] == 1);

        // Counted in whole bytes per sample, which also bounds the masks made from small samples.
        var pixels = (long)width * height;
        if (pixels > MaximumDecodedLength || pixels * header.Channels * Math.Max(1, depth / 8) > MaximumDecodedLength)
        {
            throw new InvalidDataException($"The PNG is too large: {width} × {height} pixels.");
        }

        return header;
    }
}
