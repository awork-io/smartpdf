using System.Buffers.Binary;

namespace SmartPdf.Tests.Imaging;

/// <summary>
/// A small JPEG writer for test images made of flat 8 × 8 blocks: only DC coefficients, quantisation 1,
/// no subsampling. Decoders reproduce the block values within rounding.
/// </summary>
internal static class TestJpeg
{
    /// <summary>Writes a JPEG. <paramref name="block"/> returns the component values of the block at x, y.</summary>
    internal static byte[] Encode(
        int blocksWide,
        int blocksHigh,
        int components,
        Func<int, int, int[]> block,
        int? adobeTransform = null,
        int? orientation = null,
        bool bigEndianExif = false,
        byte[]? iccProfile = null,
        int iccChunkSize = 65519,
        byte frameMarker = 0xC0,
        int precision = 8)
    {
        var jpeg = new MemoryStream();
        jpeg.Write([0xFF, 0xD8]);

        if (adobeTransform is null && components < 4)
        {
            Segment(jpeg, 0xE0, [.. "JFIF"u8, 0, 1, 2, 0, 0, 1, 0, 1, 0, 0]);
        }

        if (orientation is { } value)
        {
            Segment(jpeg, 0xE1, Exif(value, bigEndianExif));
        }

        if (iccProfile is not null)
        {
            var count = (iccProfile.Length + iccChunkSize - 1) / iccChunkSize;
            for (var i = 0; i < count; i++)
            {
                var part = iccProfile.Skip(i * iccChunkSize).Take(iccChunkSize);
                Segment(jpeg, 0xE2, [.. "ICC_PROFILE"u8, 0, (byte)(i + 1), (byte)count, .. part]);
            }
        }

        if (adobeTransform is { } transform)
        {
            Segment(jpeg, 0xEE, [.. "Adobe"u8, 0, 100, 0, 0, 0, 0, (byte)transform]);
        }

        Segment(jpeg, 0xDB, [0, .. Enumerable.Repeat((byte)1, 64)]);

        var frame = new List<byte> { (byte)precision, 0, 0, 0, 0, (byte)components };
        BinaryPrimitives.WriteUInt16BigEndian(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(frame)[1..], (ushort)(blocksHigh * 8));
        BinaryPrimitives.WriteUInt16BigEndian(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(frame)[3..], (ushort)(blocksWide * 8));
        for (var c = 1; c <= components; c++)
        {
            frame.AddRange([(byte)c, 0x11, 0]);
        }

        Segment(jpeg, frameMarker, [.. frame]);

        // DC table: the categories 0–11 as 4-bit codes. AC table: only "end of block", coded as one 0 bit.
        Segment(jpeg, 0xC4, [0x00, 0, 0, 0, 12, .. new byte[12], 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]);
        Segment(jpeg, 0xC4, [0x10, 1, .. new byte[15], 0x00]);

        var progressive = frameMarker == 0xC2;
        var scan = new List<byte> { (byte)components };
        for (var c = 1; c <= components; c++)
        {
            scan.AddRange([(byte)c, 0x00]);
        }

        scan.AddRange([0, progressive ? (byte)0 : (byte)63, 0]);
        Segment(jpeg, 0xDA, [.. scan]);

        var bits = 0;
        var bitCount = 0;
        void Write(int code, int length)
        {
            for (var i = length - 1; i >= 0; i--)
            {
                bits = (bits << 1) | ((code >> i) & 1);
                if (++bitCount == 8)
                {
                    jpeg.WriteByte((byte)bits);
                    if (bits == 0xFF)
                    {
                        jpeg.WriteByte(0);
                    }

                    bits = 0;
                    bitCount = 0;
                }
            }
        }

        var previous = new int[components];
        for (var y = 0; y < blocksHigh; y++)
        {
            for (var x = 0; x < blocksWide; x++)
            {
                var values = block(x, y);
                for (var c = 0; c < components; c++)
                {
                    var dc = 8 * (values[c] - 128);
                    var difference = dc - previous[c];
                    previous[c] = dc;
                    var size = 0;
                    while (Math.Abs(difference) >= 1 << size)
                    {
                        size++;
                    }

                    Write(size, 4);
                    Write(difference >= 0 ? difference : difference + (1 << size) - 1, size);
                    if (!progressive)
                    {
                        Write(0, 1);
                    }
                }
            }
        }

        if (bitCount > 0)
        {
            Write(0xFF, 8 - bitCount);
        }

        jpeg.Write([0xFF, 0xD9]);
        return jpeg.ToArray();
    }

    /// <summary>The JFIF YCbCr values of an RGB colour.</summary>
    internal static int[] YCbCr(int red, int green, int blue) =>
    [
        Round((0.299 * red) + (0.587 * green) + (0.114 * blue)),
        Round(128 - (0.168736 * red) - (0.331264 * green) + (0.5 * blue)),
        Round(128 + (0.5 * red) - (0.418688 * green) - (0.081312 * blue)),
    ];

    /// <summary>An APP1 payload with an IFD0 that holds only the orientation tag.</summary>
    internal static byte[] Exif(int orientation, bool bigEndian)
    {
        var tiff = new byte[26];
        tiff[0] = tiff[1] = bigEndian ? (byte)'M' : (byte)'I';
        void Short(int offset, int value)
        {
            tiff[offset + (bigEndian ? 1 : 0)] = (byte)value;
            tiff[offset + (bigEndian ? 0 : 1)] = (byte)(value >> 8);
        }

        void Long(int offset, int value) => Short(offset + (bigEndian ? 2 : 0), value);

        Short(2, 42);
        Long(4, 8);
        Short(8, 1); // one entry
        Short(10, 0x0112);
        Short(12, 3); // SHORT
        Long(14, 1);
        Short(18, orientation);
        return [.. "Exif"u8, 0, 0, .. tiff];
    }

    private static int Round(double value) => Math.Clamp((int)Math.Round(value), 0, 255);

    private static void Segment(MemoryStream jpeg, byte marker, byte[] payload)
    {
        jpeg.Write([0xFF, marker, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2)]);
        jpeg.Write(payload);
    }
}
