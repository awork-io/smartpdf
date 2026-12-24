using System.Text;

namespace SmartPdf.Core.Fonts;

/// <summary>
/// Reads single strings from the <c>name</c> table. Names are informational, so broken records are skipped.
/// </summary>
internal static class NameTable
{
    internal static string Read(ReadOnlyMemory<byte> table, int nameId)
    {
        if (table.Length < 6)
        {
            return string.Empty;
        }

        var count = FontData.UInt16(table, 2);
        var storage = FontData.UInt16(table, 4);
        var bestScore = 0;
        var best = string.Empty;
        for (var record = 6; record + 12 <= table.Length && record < 6 + (count * 12); record += 12)
        {
            var platform = FontData.UInt16(table, record);
            var encoding = FontData.UInt16(table, record + 2);
            var language = FontData.UInt16(table, record + 4);
            var length = FontData.UInt16(table, record + 8);
            var offset = storage + FontData.UInt16(table, record + 10);
            if (FontData.UInt16(table, record + 6) != nameId || offset + length > table.Length)
            {
                continue;
            }

            // Prefer US English Windows names, then any Unicode name, then Mac Roman (ASCII for these names).
            var score = (platform, encoding) switch
            {
                (3, 1 or 10) => language == 0x409 ? 3 : 2,
                (0, _) => 2,
                (1, 0) => 1,
                _ => 0,
            };
            if (score > bestScore)
            {
                var encodingUsed = platform == 1 ? Encoding.Latin1 : Encoding.BigEndianUnicode;
                (bestScore, best) = (score, encodingUsed.GetString(table.Span.Slice(offset, length)));
            }
        }

        return best;
    }
}
