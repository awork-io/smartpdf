using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace SmartPdf.Tests.Imaging;

/// <summary>A small PNG writer for test images. Row <c>y</c> uses filter type <c>y % 5</c>.</summary>
internal static class TestPng
{
    internal const int Gray = 0;
    internal const int Rgb = 2;
    internal const int Indexed = 3;
    internal const int GrayAlpha = 4;
    internal const int Rgba = 6;

    private static readonly (int X, int Y, int Dx, int Dy)[] Adam7 =
        [(0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2)];

    /// <summary>Writes a PNG. <paramref name="pixel"/> returns the samples of the pixel at x, y.</summary>
    internal static byte[] Encode(
        int width,
        int height,
        int colorType,
        int depth,
        Func<int, int, int[]> pixel,
        byte[]? palette = null,
        byte[]? transparency = null,
        byte[]? iccProfile = null,
        bool interlaced = false)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = (byte)depth;
        header[9] = (byte)colorType;
        header[12] = interlaced ? (byte)1 : (byte)0;

        var chunks = new List<(string Type, byte[] Data)> { ("IHDR", header) };
        if (iccProfile is not null)
        {
            chunks.Add(("iCCP", [.. "test"u8, 0, 0, .. Compress(iccProfile)]));
        }

        if (palette is not null)
        {
            chunks.Add(("PLTE", palette));
        }

        if (transparency is not null)
        {
            chunks.Add(("tRNS", transparency));
        }

        var filtered = new MemoryStream();
        foreach (var pass in interlaced ? Adam7 : [(0, 0, 1, 1)])
        {
            var rows = new List<byte[]>();
            for (var y = pass.Y; y < height && pass.X < width; y += pass.Dy)
            {
                var samples = new List<int>();
                for (var x = pass.X; x < width; x += pass.Dx)
                {
                    samples.AddRange(pixel(x, y));
                }

                rows.Add(Pack(samples, depth));
            }

            Filter(rows, Math.Max(1, Channels(colorType) * depth / 8), filtered);
        }

        chunks.Add(("IDAT", Compress(filtered.ToArray())));
        chunks.Add(("IEND", []));
        return Assemble(chunks);
    }

    internal static int Channels(int colorType) => colorType switch
    {
        Rgb => 3,
        GrayAlpha => 2,
        Rgba => 4,
        _ => 1,
    };

    /// <summary>Packs samples of <paramref name="depth"/> bits into one row, most significant bit first.</summary>
    internal static byte[] Pack(IReadOnlyList<int> samples, int depth)
    {
        var row = new byte[((samples.Count * depth) + 7) / 8];
        for (var i = 0; i < samples.Count; i++)
        {
            if (depth == 16)
            {
                BinaryPrimitives.WriteUInt16BigEndian(row.AsSpan(i * 2), (ushort)samples[i]);
            }
            else
            {
                row[i * depth / 8] |= (byte)(samples[i] << (8 - depth - (i * depth % 8)));
            }
        }

        return row;
    }

    internal static byte[] Assemble(IEnumerable<(string Type, byte[] Data)> chunks)
    {
        var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        var number = new byte[4];
        foreach (var (type, data) in chunks)
        {
            byte[] body = [.. Encoding.ASCII.GetBytes(type), .. data];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            png.Write(number);
            png.Write(body);
            BinaryPrimitives.WriteUInt32BigEndian(number, Crc(body));
            png.Write(number);
        }

        return png.ToArray();
    }

    internal static List<(string Type, byte[] Data)> Chunks(byte[] png)
    {
        var chunks = new List<(string, byte[])>();
        for (var offset = 8; offset < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            chunks.Add((Encoding.ASCII.GetString(png, offset + 4, 4), png.AsSpan(offset + 8, length).ToArray()));
            offset += 12 + length;
        }

        return chunks;
    }

    internal static byte[] Compress(byte[] data)
    {
        var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }

    private static void Filter(List<byte[]> rows, int step, MemoryStream output)
    {
        for (var y = 0; y < rows.Count; y++)
        {
            var row = rows[y];
            var above = y > 0 ? rows[y - 1] : new byte[row.Length];
            var type = y % 5;
            output.WriteByte((byte)type);
            for (var i = 0; i < row.Length; i++)
            {
                int left = i >= step ? row[i - step] : 0;
                int up = above[i];
                int upperLeft = i >= step ? above[i - step] : 0;
                var prediction = type switch
                {
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, upperLeft),
                    _ => 0,
                };
                output.WriteByte((byte)(row[i] - prediction));
            }
        }
    }

    private static int Paeth(int left, int up, int upperLeft)
    {
        var estimate = left + up - upperLeft;
        var (a, b, c) = (Math.Abs(estimate - left), Math.Abs(estimate - up), Math.Abs(estimate - upperLeft));
        return a <= b && a <= c ? left : b <= c ? up : upperLeft;
    }

    private static uint Crc(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
