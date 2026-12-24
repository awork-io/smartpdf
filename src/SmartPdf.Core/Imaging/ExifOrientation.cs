using System.Buffers.Binary;

namespace SmartPdf.Core.Imaging;

/// <summary>Reads the Orientation tag from the TIFF structure of Exif data.</summary>
internal static class ExifOrientation
{
    private const int OrientationTag = 0x0112;
    private const int ShortType = 3;

    /// <summary>Gets the orientation; <see cref="ImageOrientation.Normal"/> if it is missing or unreadable.</summary>
    internal static ImageOrientation Read(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8 || (!tiff.StartsWith("II"u8) && !tiff.StartsWith("MM"u8)))
        {
            return ImageOrientation.Normal;
        }

        var bigEndian = tiff[0] == 'M';
        var directory = bigEndian
            ? BinaryPrimitives.ReadUInt32BigEndian(tiff[4..])
            : BinaryPrimitives.ReadUInt32LittleEndian(tiff[4..]);
        if (directory > (uint)tiff.Length - 2)
        {
            return ImageOrientation.Normal;
        }

        var count = Short(tiff[(int)directory..], bigEndian);
        for (var i = 0; i < count; i++)
        {
            var start = (int)directory + 2 + (i * 12);
            if (start + 12 > tiff.Length)
            {
                break;
            }

            var entry = tiff.Slice(start, 12);
            if (Short(entry, bigEndian) == OrientationTag)
            {
                var value = Short(entry[8..], bigEndian);
                return Short(entry[2..], bigEndian) == ShortType && value is >= 1 and <= 8
                    ? (ImageOrientation)value
                    : ImageOrientation.Normal;
            }
        }

        return ImageOrientation.Normal;
    }

    private static int Short(ReadOnlySpan<byte> bytes, bool bigEndian) =>
        bigEndian ? BinaryPrimitives.ReadUInt16BigEndian(bytes) : BinaryPrimitives.ReadUInt16LittleEndian(bytes);
}
