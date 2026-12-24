namespace SmartPdf.Core.Fonts;

/// <summary>
/// <c>cmap</c> format 12: sorted groups covering all of Unicode.
/// </summary>
internal sealed class GroupedCharacterMap : CharacterMap
{
    private readonly ReadOnlyMemory<byte> _groups;

    internal GroupedCharacterMap(ReadOnlyMemory<byte> data)
    {
        var count = FontData.UInt32(FontData.Slice(data, 0, 16, "'cmap' format 12 subtable"), 12);
        _groups = FontData.Slice(data, 16, 12L * count, "'cmap' format 12 subtable");
    }

    internal override long Lookup(int codePoint)
    {
        var (low, high) = (0, (_groups.Length / 12) - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            var start = FontData.UInt32(_groups, 12 * middle);
            if (codePoint < start)
            {
                high = middle - 1;
            }
            else if (codePoint > FontData.UInt32(_groups, (12 * middle) + 4))
            {
                low = middle + 1;
            }
            else
            {
                return FontData.UInt32(_groups, (12 * middle) + 8) + (codePoint - start);
            }
        }

        return 0;
    }
}
