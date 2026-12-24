using System.Buffers.Binary;
using System.IO.Compression;

namespace SmartPdf.Core.Imaging;

/// <summary>Turns the compressed image data of a PNG into rows of samples and masks.</summary>
internal static class PngPixels
{
    // Deflate expands one byte into at most this many.
    private const int MaximumDeflateRatio = 1032;

    private static readonly (int X, int Y, int StepX, int StepY)[] Adam7 =
        [(0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2)];

    /// <summary>Gets the image rows without filter bytes.</summary>
    /// <param name="header">The image header.</param>
    /// <param name="compressed">The joined IDAT data.</param>
    /// <param name="isReusable">Whether the stream holds exactly the image and a correct check value.</param>
    internal static byte[] Decode(PngHeader header, byte[] compressed, out bool isReusable)
    {
        var passes = header.IsInterlaced ? Adam7 : [(0, 0, 1, 1)];
        var sizes = Array.ConvertAll(passes, pass => (
            Width: (header.Width - pass.X + pass.StepX - 1) / pass.StepX,
            Height: (header.Height - pass.Y + pass.StepY - 1) / pass.StepY));
        var filteredLength = sizes.Sum(s => s.Width > 0 ? (long)s.Height * (1 + header.RowLength(s.Width)) : 0);
        var filtered = Inflate(compressed, filteredLength, out var isExact);
        isReusable = isExact && compressed.Length > 4
            && BinaryPrimitives.ReadUInt32BigEndian(compressed.AsSpan(compressed.Length - 4)) == PngChecksum.Adler32(filtered);

        var stride = header.RowLength(header.Width);
        var samples = new byte[(long)stride * header.Height];
        var step = Math.Max(1, header.Channels * header.BitDepth / 8);
        var position = 0;

        for (var p = 0; p < passes.Length; p++)
        {
            var (width, height) = sizes[p];
            if (width <= 0 || height <= 0)
            {
                continue;
            }

            var length = header.RowLength(width);
            ReadOnlySpan<byte> above = new byte[length];
            for (var row = 0; row < height; row++)
            {
                var type = filtered[position++];
                var line = filtered.AsSpan(position, length);
                position += length;
                Unfilter(type, line, above, step);
                above = line;

                var y = passes[p].Y + (row * passes[p].StepY);
                var target = samples.AsSpan(y * stride, stride);
                if (header.IsInterlaced)
                {
                    Spread(header, line, width, target, passes[p].X, passes[p].StepX);
                }
                else
                {
                    line.CopyTo(target);
                }
            }
        }

        return samples;
    }

    /// <summary>Separates the alpha samples of a gray or RGB image with an alpha channel.</summary>
    internal static (byte[] Color, byte[] Alpha) SplitAlpha(PngHeader header, byte[] samples)
    {
        var sampleLength = header.BitDepth / 8;
        var pixelLength = header.Channels * sampleLength;
        var colorLength = pixelLength - sampleLength;
        var pixels = header.Width * header.Height;
        var color = new byte[pixels * colorLength];
        var alpha = new byte[pixels * sampleLength];

        for (var i = 0; i < pixels; i++)
        {
            samples.AsSpan(i * pixelLength, colorLength).CopyTo(color.AsSpan(i * colorLength));
            samples.AsSpan((i * pixelLength) + colorLength, sampleLength).CopyTo(alpha.AsSpan(i * sampleLength));
        }

        return (color, alpha);
    }

    /// <summary>Makes an 8-bit mask from the alpha values of palette entries, and checks every palette index.</summary>
    internal static byte[] PaletteMask(PngHeader header, byte[] samples, int entries, ReadOnlySpan<byte> alphaByEntry)
    {
        if (alphaByEntry.Length > entries)
        {
            throw new InvalidDataException("The PNG has a tRNS chunk that is longer than its palette.");
        }

        var mask = new byte[header.Width * header.Height];
        var stride = header.RowLength(header.Width);
        for (var y = 0; y < header.Height; y++)
        {
            var row = samples.AsSpan(y * stride, stride);
            for (var x = 0; x < header.Width; x++)
            {
                var index = Sample(row, x, header.BitDepth);
                if (index >= entries)
                {
                    throw new InvalidDataException("A PNG pixel points outside the palette.");
                }

                mask[(y * header.Width) + x] = index < alphaByEntry.Length ? alphaByEntry[index] : (byte)0xFF;
            }
        }

        return mask;
    }

    /// <summary>Makes an 8-bit mask that hides the one gray level or color named by a tRNS chunk.</summary>
    internal static byte[] ColorKeyMask(PngHeader header, byte[] samples, ReadOnlySpan<byte> transparency)
    {
        var channels = header.Channels;
        if (transparency.Length != 2 * channels)
        {
            throw new InvalidDataException("The PNG has a tRNS chunk with a wrong length.");
        }

        Span<int> key = stackalloc int[3];
        for (var c = 0; c < channels; c++)
        {
            key[c] = BinaryPrimitives.ReadUInt16BigEndian(transparency[(2 * c)..]) & ((1 << header.BitDepth) - 1);
        }

        var mask = new byte[header.Width * header.Height];
        var stride = header.RowLength(header.Width);
        for (var y = 0; y < header.Height; y++)
        {
            var row = samples.AsSpan(y * stride, stride);
            for (var x = 0; x < header.Width; x++)
            {
                var matches = true;
                for (var c = 0; c < channels; c++)
                {
                    matches &= Sample(row, (x * channels) + c, header.BitDepth) == key[c];
                }

                mask[(y * header.Width) + x] = matches ? (byte)0 : (byte)0xFF;
            }
        }

        return mask;
    }

    private static byte[] Inflate(byte[] compressed, long length, out bool isExact)
    {
        const string TooShort = "The PNG image data is too short.";
        if (length / MaximumDeflateRatio > compressed.Length)
        {
            throw new InvalidDataException(TooShort);
        }

        var output = new byte[length];
        int read;
        try
        {
            using var zlib = new ZLibStream(new MemoryStream(compressed), CompressionMode.Decompress);
            read = zlib.ReadAtLeast(output, output.Length, throwOnEndOfStream: false);
            isExact = read == output.Length && zlib.ReadByte() < 0;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            throw new InvalidDataException("The PNG image data is not valid compressed data.", exception);
        }

        return read == output.Length ? output : throw new InvalidDataException(TooShort);
    }

    private static void Unfilter(byte type, Span<byte> line, ReadOnlySpan<byte> above, int step)
    {
        if (type > 4)
        {
            throw new InvalidDataException($"The PNG has an unknown row filter {type}.");
        }

        for (var i = 0; i < line.Length && type != 0; i++)
        {
            int left = i >= step ? line[i - step] : 0;
            int up = above[i];
            var prediction = type switch
            {
                1 => left,
                2 => up,
                3 => (left + up) / 2,
                _ => Paeth(left, up, i >= step ? above[i - step] : 0),
            };
            line[i] = (byte)(line[i] + prediction);
        }
    }

    private static int Paeth(int left, int up, int upperLeft)
    {
        var estimate = left + up - upperLeft;
        var toLeft = Math.Abs(estimate - left);
        var toUp = Math.Abs(estimate - up);
        var toUpperLeft = Math.Abs(estimate - upperLeft);
        return toLeft <= toUp && toLeft <= toUpperLeft ? left : toUp <= toUpperLeft ? up : upperLeft;
    }

    // Puts the pixels of one interlace pass row at their place in the full row.
    private static void Spread(PngHeader header, ReadOnlySpan<byte> line, int width, Span<byte> target, int x, int step)
    {
        var bits = header.Channels * header.BitDepth;
        for (var i = 0; i < width; i++)
        {
            var column = x + (i * step);
            if (bits >= 8)
            {
                line.Slice(i * bits / 8, bits / 8).CopyTo(target[(column * bits / 8)..]);
            }
            else
            {
                target[column * bits / 8] |= (byte)(Sample(line, i, bits) << (8 - bits - (column * bits % 8)));
            }
        }
    }

    // Reads sample number `index` of a row; samples under 8 bits are packed from the most significant bit.
    private static int Sample(ReadOnlySpan<byte> row, int index, int depth) => depth switch
    {
        16 => BinaryPrimitives.ReadUInt16BigEndian(row[(index * 2)..]),
        8 => row[index],
        _ => (row[index * depth / 8] >> (8 - depth - (index * depth % 8))) & ((1 << depth) - 1),
    };
}
