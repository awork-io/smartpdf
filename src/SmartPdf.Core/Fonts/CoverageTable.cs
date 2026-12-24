namespace SmartPdf.Core.Fonts;

/// <summary>An OpenType coverage table, format 1 (glyph list) or 2 (glyph ranges).</summary>
internal sealed class CoverageTable
{
    // Each range maps the glyphs Start..End to the coverage indices Index..; format 1 has one glyph per range.
    private readonly (ushort Start, ushort End, int Index)[] _ranges;

    private CoverageTable((ushort Start, ushort End, int Index)[] ranges) => _ranges = ranges;

    internal static CoverageTable Parse(LayoutReader reader, int offset)
    {
        var format = reader.UInt16(offset);
        var count = reader.UInt16(offset + 2);
        reader.Charge(count);
        var ranges = new (ushort, ushort, int)[count];
        switch (format)
        {
            case 1:
                for (var i = 0; i < count; i++)
                {
                    var glyph = reader.UInt16(offset + 4 + (2 * i));
                    ranges[i] = (glyph, glyph, i);
                }

                break;
            case 2:
                for (var i = 0; i < count; i++)
                {
                    var record = offset + 4 + (6 * i);
                    ranges[i] = (reader.UInt16(record), reader.UInt16(record + 2), reader.UInt16(record + 4));
                }

                break;
            default:
                throw new InvalidDataException($"Unknown coverage format {format}.");
        }

        return new CoverageTable(ranges);
    }

    /// <summary>Gets the coverage index of a glyph, or -1 when the glyph is not covered.</summary>
    internal int IndexOf(ushort glyphId)
    {
        for (int low = 0, high = _ranges.Length - 1; low <= high;)
        {
            var middle = (low + high) >> 1;
            var (start, end, index) = _ranges[middle];
            if (glyphId < start)
            {
                high = middle - 1;
            }
            else if (glyphId > end)
            {
                low = middle + 1;
            }
            else
            {
                return index + glyphId - start;
            }
        }

        return -1;
    }
}
