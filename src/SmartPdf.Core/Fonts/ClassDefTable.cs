namespace SmartPdf.Core.Fonts;

/// <summary>An OpenType class definition table, format 1 (class list) or 2 (class ranges).</summary>
internal sealed class ClassDefTable
{
    private readonly (ushort Start, ushort End, ushort Class)[] _ranges;

    private ClassDefTable((ushort Start, ushort End, ushort Class)[] ranges) => _ranges = ranges;

    /// <summary>A table that puts every glyph in class 0, used when a font omits the table.</summary>
    internal static ClassDefTable Empty { get; } = new([]);

    internal static ClassDefTable Parse(LayoutReader reader, int offset)
    {
        var format = reader.UInt16(offset);
        (ushort, ushort, ushort)[] ranges;
        switch (format)
        {
            case 1:
                var first = reader.UInt16(offset + 2);
                var classes = reader.CountedArray(offset + 4);
                ranges = new (ushort, ushort, ushort)[Math.Min(classes.Length, 0x10000 - first)];
                for (var i = 0; i < ranges.Length; i++)
                {
                    var glyph = (ushort)(first + i);
                    ranges[i] = (glyph, glyph, classes[i]);
                }

                break;
            case 2:
                var count = reader.UInt16(offset + 2);
                reader.Charge(count);
                ranges = new (ushort, ushort, ushort)[count];
                for (var i = 0; i < count; i++)
                {
                    var record = offset + 4 + (6 * i);
                    ranges[i] = (reader.UInt16(record), reader.UInt16(record + 2), reader.UInt16(record + 4));
                }

                break;
            default:
                throw new InvalidDataException($"Unknown class definition format {format}.");
        }

        return new ClassDefTable(ranges);
    }

    /// <summary>Gets the class of a glyph; glyphs that are not listed are in class 0.</summary>
    internal int ClassOf(ushort glyphId)
    {
        for (int low = 0, high = _ranges.Length - 1; low <= high;)
        {
            var middle = (low + high) >> 1;
            var (start, end, value) = _ranges[middle];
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
                return value;
            }
        }

        return 0;
    }
}
