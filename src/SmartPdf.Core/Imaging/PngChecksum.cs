namespace SmartPdf.Core.Imaging;

/// <summary>The two check values of a PNG: CRC-32 over chunks and Adler-32 over the image data.</summary>
internal static class PngChecksum
{
    private static readonly uint[] Table = BuildTable();

    internal static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc = Table[(byte)(crc ^ value)] ^ (crc >> 8);
        }

        return ~crc;
    }

    internal static uint Adler32(ReadOnlySpan<byte> data)
    {
        // 5552 bytes are the most that cannot overflow before the next modulo.
        uint a = 1;
        uint b = 0;
        while (!data.IsEmpty)
        {
            var block = data[..Math.Min(data.Length, 5552)];
            foreach (var value in block)
            {
                a += value;
                b += a;
            }

            a %= 65521;
            b %= 65521;
            data = data[block.Length..];
        }

        return (b << 16) | a;
    }

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < table.Length; n++)
        {
            var value = n;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            }

            table[n] = value;
        }

        return table;
    }
}
