using System.Buffers.Binary;

namespace SmartPdf.Core.Imaging;

/// <summary>Checks the header of an ICC profile before it is embedded.</summary>
internal static class IccProfileHeader
{
    private const int HeaderAndTagCountLength = 132;

    /// <summary>Whether the profile is complete, at most version 4, and describes the given color model.</summary>
    internal static bool Matches(ReadOnlySpan<byte> profile, ImageColorSpace colorSpace)
    {
        if (profile.Length < HeaderAndTagCountLength)
        {
            return false;
        }

        var size = BinaryPrimitives.ReadUInt32BigEndian(profile);
        var deviceClass = profile.Slice(12, 4);
        var connectionSpace = profile.Slice(20, 4);
        var expectedSpace = colorSpace switch
        {
            ImageColorSpace.Gray => "GRAY"u8,
            ImageColorSpace.Rgb => "RGB "u8,
            _ => "CMYK"u8,
        };

        return size >= HeaderAndTagCountLength && size <= (uint)profile.Length
            && profile[8] <= 4
            && (deviceClass.SequenceEqual("mntr"u8) || deviceClass.SequenceEqual("prtr"u8)
                || deviceClass.SequenceEqual("scnr"u8) || deviceClass.SequenceEqual("spac"u8))
            && profile.Slice(16, 4).SequenceEqual(expectedSpace)
            && (connectionSpace.SequenceEqual("XYZ "u8) || connectionSpace.SequenceEqual("Lab "u8))
            && profile.Slice(36, 4).SequenceEqual("acsp"u8);
    }
}
