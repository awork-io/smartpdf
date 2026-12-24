namespace SmartPdf.Core.Fonts;

/// <summary>
/// <c>cmap</c> format 4: sorted segments of the Basic Multilingual Plane.
/// </summary>
internal sealed class SegmentedCharacterMap : CharacterMap
{
    private readonly ReadOnlyMemory<byte> _data;
    private readonly int _segments;

    internal SegmentedCharacterMap(ReadOnlyMemory<byte> data)
    {
        _data = data;
        _segments = FontData.UInt16(FontData.Slice(data, 0, 14, "'cmap' format 4 subtable"), 6) / 2;
        FontData.Slice(data, 0, 16 + (8L * _segments), "'cmap' format 4 subtable");
    }

    internal override long Lookup(int codePoint)
    {
        if (codePoint > 0xFFFF)
        {
            return 0;
        }

        // First segment whose end code is not below the code point.
        var (low, high) = (0, _segments);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (FontData.UInt16(_data, 14 + (2 * middle)) < codePoint)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        if (low == _segments)
        {
            return 0;
        }

        var start = FontData.UInt16(_data, 16 + (2 * _segments) + (2 * low));
        if (codePoint < start)
        {
            return 0;
        }

        var delta = FontData.UInt16(_data, 16 + (4 * _segments) + (2 * low));
        var rangeOffsetPosition = 16 + (6 * _segments) + (2 * low);
        var rangeOffset = FontData.UInt16(_data, rangeOffsetPosition);
        if (rangeOffset == 0)
        {
            return (codePoint + delta) & 0xFFFF;
        }

        var position = rangeOffsetPosition + rangeOffset + (2 * (codePoint - start));
        if (position + 2 > _data.Length)
        {
            return 0;
        }

        var glyph = FontData.UInt16(_data, position);
        return glyph == 0 ? 0 : (glyph + delta) & 0xFFFF;
    }
}
