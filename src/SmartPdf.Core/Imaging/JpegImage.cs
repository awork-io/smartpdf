using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;

namespace SmartPdf.Core.Imaging;

/// <summary>A JPEG file: its header facts and the bytes to embed. Pixels are not decoded.</summary>
public sealed class JpegImage : RasterImage
{
    private const byte StartOfScan = 0xDA;
    private const byte EndOfImage = 0xD9;

    private JpegImage(
        int width,
        int height,
        ImageColorSpace colorSpace,
        ReadOnlyMemory<byte>? embeddedProfile,
        ImageOrientation orientation,
        int? adobeTransform,
        ReadOnlyMemory<byte> data)
        : base(width, height, colorSpace, embeddedProfile, orientation)
    {
        AdobeTransform = adobeTransform;
        Data = data;
    }

    /// <summary>Gets the file from its start to the end-of-image marker.</summary>
    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>Gets the color transform of the Adobe APP14 marker (0 none, 1 YCbCr, 2 YCCK), or null without one.</summary>
    public int? AdobeTransform { get; }

    /// <summary>Gets whether the samples are inverted CMYK, as Adobe applications write it.</summary>
    public bool IsInvertedCmyk => ColorSpace == ImageColorSpace.Cmyk && AdobeTransform is not null;

    /// <summary>Reads a JPEG. Keeps a reference to <paramref name="data"/> instead of copying it.</summary>
    /// <param name="data">The file content.</param>
    /// <param name="image">The image, if the data is a supported JPEG.</param>
    /// <param name="error">Why the data cannot be used.</param>
    public static bool TryParse(
        ReadOnlyMemory<byte> data,
        [NotNullWhen(true)] out JpegImage? image,
        [NotNullWhen(false)] out string? error)
    {
        try
        {
            image = Parse(data);
            error = null;
            return true;
        }
        catch (InvalidDataException exception)
        {
            image = null;
            error = exception.Message;
            return false;
        }
    }

    private static JpegImage Parse(ReadOnlyMemory<byte> data)
    {
        var bytes = data.Span;
        if (!bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8]))
        {
            throw new InvalidDataException("The data is not a JPEG.");
        }

        (int Width, int Height, int Components)? frame = null;
        var hasScan = false;
        int? adobeTransform = null;
        ImageOrientation? orientation = null;
        var profileParts = new Dictionary<int, ReadOnlyMemory<byte>>();
        var profilePartCount = 0;
        var offset = 2;

        while (true)
        {
            if (offset < bytes.Length && bytes[offset] != 0xFF)
            {
                throw new InvalidDataException($"The JPEG has no marker at byte {offset}.");
            }

            while (offset < bytes.Length && bytes[offset] == 0xFF)
            {
                offset++;
            }

            if (offset >= bytes.Length)
            {
                throw new InvalidDataException("The JPEG stops before its end marker.");
            }

            var marker = bytes[offset++];
            if (marker == EndOfImage)
            {
                break;
            }

            if (marker is 0x01 or (>= 0xD0 and <= 0xD7))
            {
                continue; // Markers without a length.
            }

            if (marker is 0x00 or 0xD8 || offset + 2 > bytes.Length)
            {
                throw new InvalidDataException("The JPEG has a broken marker or stops before its end marker.");
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(bytes[offset..]);
            if (length < 2 || offset + length > bytes.Length)
            {
                throw new InvalidDataException("A JPEG segment reaches past the end of the data.");
            }

            var payload = data.Slice(offset + 2, length - 2);
            var segment = payload.Span;
            offset += length;

            switch (marker)
            {
                case 0xC0 or 0xC1 or 0xC2 when frame is null:
                    frame = ReadFrame(segment);
                    break;
                case 0xC4 or 0xC8 or 0xCC:
                    break; // Huffman tables and two reserved or arithmetic markers that are not frames.
                case >= 0xC0 and <= 0xCF:
                    throw new InvalidDataException("Unsupported JPEG coding: only one Huffman-coded frame, baseline, extended or progressive.");
                case StartOfScan:
                    if (frame is null)
                    {
                        throw new InvalidDataException("The JPEG has image data before its frame header.");
                    }

                    hasScan = true;
                    offset = EndOfEntropyData(bytes, offset);
                    break;
                case 0xE1 when orientation is null && segment.StartsWith("Exif\0\0"u8):
                    orientation = ExifOrientation.Read(segment[6..]);
                    break;
                case 0xE2 when segment.Length >= 14 && segment.StartsWith("ICC_PROFILE\0"u8):
                    profileParts[segment[12]] = payload[14..];
                    profilePartCount = segment[13];
                    break;
                case 0xEE when segment.Length >= 12 && segment.StartsWith("Adobe"u8):
                    adobeTransform = segment[11];
                    break;
            }
        }

        if (frame is not { } header || !hasScan)
        {
            throw new InvalidDataException("The JPEG has no image data.");
        }

        var colorSpace = header.Components switch
        {
            1 => ImageColorSpace.Gray,
            3 => ImageColorSpace.Rgb,
            _ => ImageColorSpace.Cmyk,
        };
        return new JpegImage(
            header.Width,
            header.Height,
            colorSpace,
            JoinProfile(profileParts, profilePartCount),
            orientation ?? ImageOrientation.Normal,
            adobeTransform,
            data[..offset]);
    }

    private static (int Width, int Height, int Components) ReadFrame(ReadOnlySpan<byte> segment)
    {
        if (segment.Length < 6 || segment.Length != 6 + (3 * segment[5]))
        {
            throw new InvalidDataException("The JPEG frame header has a wrong length.");
        }

        if (segment[0] != 8)
        {
            throw new InvalidDataException("Only 8-bit JPEGs are supported.");
        }

        var height = BinaryPrimitives.ReadUInt16BigEndian(segment[1..]);
        var width = BinaryPrimitives.ReadUInt16BigEndian(segment[3..]);
        if (width == 0 || height == 0)
        {
            throw new InvalidDataException("The JPEG has an invalid size.");
        }

        var components = segment[5];
        return components is 1 or 3 or 4
            ? (width, height, components)
            : throw new InvalidDataException($"Unsupported number of JPEG components: {components}.");
    }

    // Entropy-coded data ends at the next marker. Inside it, FF 00 is a data byte and FF D0–D7 restart the coder.
    private static int EndOfEntropyData(ReadOnlySpan<byte> bytes, int offset)
    {
        while (offset + 1 < bytes.Length)
        {
            if (bytes[offset] == 0xFF && bytes[offset + 1] is not (0x00 or 0xFF or (>= 0xD0 and <= 0xD7)))
            {
                return offset;
            }

            offset++;
        }

        return bytes.Length;
    }

    // A profile larger than one segment is split into numbered parts. A missing part makes it unreadable.
    private static ReadOnlyMemory<byte>? JoinProfile(Dictionary<int, ReadOnlyMemory<byte>> parts, int count)
    {
        if (parts.Count == 0)
        {
            return null;
        }

        var profile = new MemoryStream();
        for (var number = 1; number <= count; number++)
        {
            if (!parts.TryGetValue(number, out var part))
            {
                return ReadOnlyMemory<byte>.Empty;
            }

            profile.Write(part.Span);
        }

        return profile.ToArray();
    }
}
