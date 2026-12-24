namespace SmartPdf.Core.Fonts;

/// <summary>The horizontal format 0 subtables of the legacy <c>kern</c> table.</summary>
internal sealed class KerningTable
{
    // Each entry is left glyph, right glyph, value (6 bytes), sorted by the two glyphs.
    private readonly (ReadOnlyMemory<byte> Pairs, bool Override)[] _subtables;

    private KerningTable((ReadOnlyMemory<byte> Pairs, bool Override)[] subtables) => _subtables = subtables;

    internal static KerningTable Parse(LayoutReader reader)
    {
        if (reader.UInt16(0) != 0)
        {
            throw new InvalidDataException("Unknown kern version.");
        }

        var count = reader.UInt16(2);
        var subtables = new List<(ReadOnlyMemory<byte>, bool)>();
        var offset = 4;
        for (var i = 0; i < count; i++)
        {
            reader.Charge(1);
            var length = reader.UInt16(offset + 2);
            var coverage = reader.UInt16(offset + 4);

            // Format 0, horizontal, not a minimum table and not cross-stream.
            if ((coverage & 0xFF07) == 0x0001)
            {
                var pairs = reader.UInt16(offset + 6);
                subtables.Add((reader.Slice(offset + 14, 6L * pairs), (coverage & 0x8) != 0));

                // The 16-bit length overflows for large tables, so the pair count decides.
                length = (ushort)Math.Max(length, Math.Min(14 + (6 * pairs), ushort.MaxValue));
            }

            if (length == 0)
            {
                break;
            }

            offset += length;
        }

        return new KerningTable([.. subtables]);
    }

    /// <summary>Gets the adjustment between two glyphs, in font units.</summary>
    internal int Get(ushort left, ushort right)
    {
        var key = ((uint)left << 16) | right;
        var total = 0;
        foreach (var (pairs, replaces) in _subtables)
        {
            for (int low = 0, high = (pairs.Length / 6) - 1; low <= high;)
            {
                var middle = (low + high) >> 1;
                var found = FontData.UInt32(pairs, 6 * middle);
                if (key < found)
                {
                    high = middle - 1;
                }
                else if (key > found)
                {
                    low = middle + 1;
                }
                else
                {
                    var value = FontData.Int16(pairs, (6 * middle) + 4);
                    total = replaces ? value : total + value;
                    break;
                }
            }
        }

        return total;
    }
}
