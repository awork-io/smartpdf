using System.Buffers.Binary;
using System.Text;

namespace SmartPdf.Tests.Imaging;

/// <summary>ICC profiles for tests: the bundled sRGB profile and two minimal synthetic ones.</summary>
internal static class TestIcc
{
    internal static byte[] Rgb { get; } = File.ReadAllBytes(
        Path.Combine(RepositoryLayout.Root, "src", "SmartPdf.Core", "Document", "sRGB-v2-magic.icc"));

    /// <summary>A gamma 2.2 gray display profile.</summary>
    internal static byte[] Gray { get; } = Profile("mntr", "GRAY", "XYZ ", [("kTRC", Curve(2.2))]);

    /// <summary>
    /// A CMYK output profile with a 2-point lookup table: with black ink the result is black, else it is the
    /// colour 1 − (C, M, Y). Good enough to check rendering at the corners.
    /// </summary>
    internal static byte[] Cmyk { get; } = Profile("prtr", "CMYK", "Lab ", [("A2B0", CmykToLab())]);

    private static byte[] Profile(string deviceClass, string space, string connectionSpace, (string Tag, byte[] Data)[] tags)
    {
        byte[] description = [.. "desc"u8, 0, 0, 0, 0, 0, 0, 0, 5, .. "Test"u8, 0, .. new byte[4 + 4 + 2 + 1 + 67]];
        byte[] copyright = [.. "text"u8, 0, 0, 0, 0, .. "CC0"u8, 0];
        byte[] white = [.. "XYZ "u8, 0, 0, 0, 0, 0, 0, 0xF6, 0xD6, 0, 1, 0, 0, 0, 0, 0xD3, 0x2D];
        (string Tag, byte[] Data)[] all = [("desc", description), ("cprt", copyright), ("wtpt", white), .. tags];

        var profile = new List<byte>(new byte[128 + 4 + (all.Length * 12)]);
        var table = new List<(int Offset, int Length)>();
        foreach (var (_, data) in all)
        {
            table.Add((profile.Count, data.Length));
            profile.AddRange(data);
            profile.AddRange(new byte[(4 - (profile.Count % 4)) % 4]);
        }

        var bytes = profile.ToArray();
        var span = bytes.AsSpan();
        BinaryPrimitives.WriteInt32BigEndian(span, bytes.Length);
        BinaryPrimitives.WriteInt32BigEndian(span[8..], 0x02400000);
        Encoding.ASCII.GetBytes(deviceClass + space + connectionSpace, span[12..]);
        "acsp"u8.CopyTo(span[36..]);
        white.AsSpan(8).CopyTo(span[68..]);
        BinaryPrimitives.WriteInt32BigEndian(span[128..], all.Length);
        for (var i = 0; i < all.Length; i++)
        {
            var entry = span[(132 + (i * 12))..];
            Encoding.ASCII.GetBytes(all[i].Tag, entry);
            BinaryPrimitives.WriteInt32BigEndian(entry[4..], table[i].Offset);
            BinaryPrimitives.WriteInt32BigEndian(entry[8..], table[i].Length);
        }

        return bytes;
    }

    private static byte[] Curve(double gamma)
    {
        var fixedPoint = (int)Math.Round(gamma * 256);
        return [.. "curv"u8, 0, 0, 0, 0, 0, 0, 0, 1, (byte)(fixedPoint >> 8), (byte)fixedPoint];
    }

    private static byte[] CmykToLab()
    {
        // lut8Type: identity matrix and curves around a CLUT with C as the slowest-changing input.
        var table = new List<byte>([.. "mft1"u8, 0, 0, 0, 0, 4, 3, 2, 0]);
        for (var i = 0; i < 9; i++)
        {
            table.AddRange([0, i % 4 == 0 ? (byte)1 : (byte)0, 0, 0]);
        }

        var identity = Enumerable.Range(0, 256).Select(static v => (byte)v).ToArray();
        for (var i = 0; i < 4; i++)
        {
            table.AddRange(identity);
        }

        for (var corner = 0; corner < 16; corner++)
        {
            var black = (corner & 1) != 0;
            table.AddRange(Lab(
                !black && (corner & 8) == 0 ? 1 : 0,
                !black && (corner & 4) == 0 ? 1 : 0,
                !black && (corner & 2) == 0 ? 1 : 0));
        }

        for (var i = 0; i < 3; i++)
        {
            table.AddRange(identity);
        }

        return [.. table];
    }

    // sRGB primaries are only 0 or 1 here, so no gamma step is needed. XYZ is relative to D50.
    private static byte[] Lab(int red, int green, int blue)
    {
        var x = F(((0.4361 * red) + (0.3851 * green) + (0.1431 * blue)) / 0.9642);
        var y = F((0.2225 * red) + (0.7169 * green) + (0.0606 * blue));
        var z = F(((0.0139 * red) + (0.0971 * green) + (0.7142 * blue)) / 0.8249);
        return [Byte(((116 * y) - 16) * 255 / 100), Byte((500 * (x - y)) + 128), Byte((200 * (y - z)) + 128)];

        static double F(double t) => t > 0.008856 ? Math.Cbrt(t) : (7.787 * t) + (16.0 / 116);

        static byte Byte(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);
    }
}
