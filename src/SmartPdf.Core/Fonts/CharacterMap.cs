namespace SmartPdf.Core.Fonts;

/// <summary>
/// A Unicode <c>cmap</c> subtable. Lookups never fail: unmapped or broken entries yield 0.
/// </summary>
internal abstract class CharacterMap
{
    internal abstract long Lookup(int codePoint);

    /// <summary>Picks the richest Unicode subtable: format 12 first, then format 4.</summary>
    internal static CharacterMap Parse(ReadOnlyMemory<byte> cmap)
    {
        var records = FontData.Slice(cmap, 4, FontData.UInt16(cmap, 2) * 8, "'cmap' table");
        var bestScore = 0;
        var bestOffset = 0L;
        for (var i = 0; i < records.Length; i += 8)
        {
            var platform = FontData.UInt16(records, i);
            var encoding = FontData.UInt16(records, i + 2);
            var offset = FontData.UInt32(records, i + 4);
            var format = FontData.UInt16(FontData.Slice(cmap, offset, 2, "'cmap' subtable"), 0);
            var score = (format, platform, encoding) switch
            {
                (12, 3, 10) => 4,
                (12, 0, _) => 3,
                (4, 3, 1) => 2,
                (4, 0, _) => 1,
                _ => 0,
            };

            if (score > bestScore)
            {
                (bestScore, bestOffset) = (score, offset);
            }
        }

        if (bestScore == 0)
        {
            throw new InvalidDataException("The font has no Unicode cmap (format 4 or 12).");
        }

        // The declared subtable length is unreliable in real fonts, so the table end is the bound.
        var subtable = cmap[(int)bestOffset..];
        return bestScore >= 3 ? new GroupedCharacterMap(subtable) : new SegmentedCharacterMap(subtable);
    }
}
