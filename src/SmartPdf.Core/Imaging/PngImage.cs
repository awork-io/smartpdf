using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Text;

namespace SmartPdf.Core.Imaging;

/// <summary>A decoded PNG file, with transparency split into a separate mask.</summary>
public sealed class PngImage : RasterImage
{
    private const int MaximumProfileLength = 16 * 1024 * 1024;

    private PngImage(
        PngHeader header,
        ReadOnlyMemory<byte>? embeddedProfile,
        ReadOnlyMemory<byte> palette,
        ReadOnlyMemory<byte> data,
        bool isPredicted,
        ReadOnlyMemory<byte> alpha,
        int alphaBitsPerComponent)
        : base(header.Width, header.Height, header.ColorSpace, embeddedProfile, ImageOrientation.Normal)
    {
        BitsPerComponent = header.BitDepth;
        Palette = palette;
        Data = data;
        IsPredicted = isPredicted;
        Alpha = alpha;
        AlphaBitsPerComponent = alpha.IsEmpty ? 0 : alphaBitsPerComponent;
    }

    /// <summary>Gets the bits per color sample or palette index.</summary>
    public int BitsPerComponent { get; }

    /// <summary>Gets the RGB palette, three bytes per entry. Empty unless the samples are palette indexes.</summary>
    public ReadOnlyMemory<byte> Palette { get; }

    /// <summary>
    /// Gets the color samples without alpha: the file's own zlib stream when <see cref="IsPredicted"/>,
    /// else uncompressed rows, each padded to a whole byte.
    /// </summary>
    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>Gets whether <see cref="Data"/> is a zlib stream of rows with PNG filter bytes.</summary>
    public bool IsPredicted { get; }

    /// <summary>Gets the opacity of each pixel as uncompressed rows. Empty if the image is opaque.</summary>
    public ReadOnlyMemory<byte> Alpha { get; }

    /// <summary>Gets the bits per <see cref="Alpha"/> sample, 8 or 16; 0 if the image is opaque.</summary>
    public int AlphaBitsPerComponent { get; }

    /// <summary>Reads and decodes a PNG.</summary>
    /// <param name="data">The file content.</param>
    /// <param name="image">The image, if the data is a supported PNG.</param>
    /// <param name="error">Why the data cannot be used.</param>
    public static bool TryParse(
        ReadOnlyMemory<byte> data,
        [NotNullWhen(true)] out PngImage? image,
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

    private static PngImage Parse(ReadOnlyMemory<byte> file)
    {
        var bytes = file.Span;
        if (!bytes.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            throw new InvalidDataException("The data is not a PNG.");
        }

        PngHeader? header = null;
        ReadOnlyMemory<byte> palette = default;
        ReadOnlyMemory<byte>? transparency = null;
        ReadOnlyMemory<byte>? profile = null;
        var compressed = new MemoryStream();
        var previousType = string.Empty;
        var offset = 8;

        while (previousType != "IEND")
        {
            // Each chunk is a length, a type, the data and a CRC over type and data.
            if (bytes.Length - offset < 12 || BinaryPrimitives.ReadUInt32BigEndian(bytes[offset..]) > (uint)(bytes.Length - offset - 12))
            {
                throw new InvalidDataException("The PNG stops before its IEND chunk.");
            }

            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(bytes[offset..]);
            var type = Encoding.Latin1.GetString(bytes.Slice(offset + 4, 4));
            var data = file.Slice(offset + 8, length);
            if (BinaryPrimitives.ReadUInt32BigEndian(bytes[(offset + 8 + length)..]) != PngChecksum.Crc32(bytes.Slice(offset + 4, length + 4)))
            {
                throw new InvalidDataException("A PNG chunk has a wrong CRC.");
            }

            offset += 12 + length;

            if (header is null && type != "IHDR")
            {
                throw new InvalidDataException("The PNG does not start with an IHDR chunk.");
            }

            switch (type)
            {
                case "IHDR" when header is null:
                    header = PngHeader.Read(data.Span);
                    break;
                case "PLTE" when palette.IsEmpty && compressed.Length == 0:
                    palette = length is > 0 and <= 768 && length % 3 == 0 && header!.Value.ColorSpace == ImageColorSpace.Rgb
                        ? data
                        : throw new InvalidDataException("The PNG has an invalid PLTE chunk.");
                    break;
                case "tRNS" when compressed.Length == 0:
                    transparency = data;
                    break;
                case "iCCP" when profile is null && compressed.Length == 0:
                    profile = ReadProfile(data.Span);
                    break;
                case "IDAT" when compressed.Length == 0 || previousType == "IDAT":
                    compressed.Write(data.Span);
                    break;
                case "IEND":
                    break;
                default:
                    // A lower-case first letter marks a chunk that a decoder may skip.
                    if (!char.IsAsciiLetterLower(type[0]))
                    {
                        throw new InvalidDataException($"The PNG has an unknown or misplaced critical chunk '{type}'.");
                    }

                    break;
            }

            previousType = type;
        }

        if (compressed.Length == 0)
        {
            throw new InvalidDataException("The PNG has no IDAT chunk.");
        }

        return Decode(header!.Value, compressed.ToArray(), palette, transparency, profile);
    }

    private static PngImage Decode(
        PngHeader header,
        byte[] compressed,
        ReadOnlyMemory<byte> palette,
        ReadOnlyMemory<byte>? transparency,
        ReadOnlyMemory<byte>? profile)
    {
        if (header.IsIndexed && palette.IsEmpty)
        {
            throw new InvalidDataException("The PNG has no PLTE chunk.");
        }

        var samples = PngPixels.Decode(header, compressed, out var isReusable);
        byte[] alpha = [];
        var alphaBits = 8;

        if (header.HasAlphaChannel)
        {
            (samples, alpha) = PngPixels.SplitAlpha(header, samples);
            alphaBits = header.BitDepth;
        }
        else if (header.IsIndexed)
        {
            alpha = PngPixels.PaletteMask(header, samples, palette.Length / 3, transparency.GetValueOrDefault().Span);
        }
        else if (transparency is { } key)
        {
            alpha = PngPixels.ColorKeyMask(header, samples, key.Span);
        }

        // PNG's own stream is embedded as it is when it needs no change: PDF reads the same row filters.
        var isPredicted = isReusable && !header.HasAlphaChannel && !header.IsInterlaced;
        return new PngImage(
            header,
            profile,
            header.IsIndexed ? palette : default,
            isPredicted ? compressed : samples,
            isPredicted,
            alpha.AsSpan().ContainsAnyExcept((byte)0xFF) ? alpha : default(ReadOnlyMemory<byte>),
            alphaBits);
    }

    // The profile is optional, so a broken one is reported as unreadable (empty) instead of failing the image.
    private static ReadOnlyMemory<byte> ReadProfile(ReadOnlySpan<byte> chunk)
    {
        var nameEnd = chunk.IndexOf((byte)0);
        if (nameEnd < 1 || nameEnd + 2 > chunk.Length || chunk[nameEnd + 1] != 0)
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        try
        {
            using var zlib = new ZLibStream(new MemoryStream(chunk[(nameEnd + 2)..].ToArray()), CompressionMode.Decompress);
            var profile = new MemoryStream();
            var buffer = new byte[4096];
            for (int read; (read = zlib.Read(buffer)) > 0 && profile.Length <= MaximumProfileLength;)
            {
                profile.Write(buffer, 0, read);
            }

            return profile.Length <= MaximumProfileLength ? profile.ToArray() : ReadOnlyMemory<byte>.Empty;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            return ReadOnlyMemory<byte>.Empty;
        }
    }
}
