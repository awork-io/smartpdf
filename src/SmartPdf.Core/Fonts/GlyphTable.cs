namespace SmartPdf.Core.Fonts;

/// <summary>
/// The <c>loca</c> and <c>glyf</c> tables, fully validated up front so later reads cannot fail.
/// </summary>
internal sealed class GlyphTable
{
    private readonly ReadOnlyMemory<byte> _glyf;
    private readonly int[] _offsets;
    private readonly Dictionary<int, ushort[]> _components = [];

    internal GlyphTable(ReadOnlyMemory<byte> loca, ReadOnlyMemory<byte> glyf, int glyphCount, bool longOffsets)
    {
        _glyf = glyf;
        var entries = FontData.Slice(loca, 0, (glyphCount + 1L) * (longOffsets ? 4 : 2), "'loca' table");
        _offsets = new int[glyphCount + 1];
        var previous = 0L;
        for (var i = 0; i <= glyphCount; i++)
        {
            long offset = longOffsets ? FontData.UInt32(entries, i * 4) : 2 * FontData.UInt16(entries, i * 2);
            if (offset < previous || offset > glyf.Length)
            {
                throw new InvalidDataException($"Invalid 'loca' entry for glyph {i}.");
            }

            _offsets[i] = (int)offset;
            previous = offset;
        }

        for (var glyph = 0; glyph < glyphCount; glyph++)
        {
            var data = Data(glyph);
            if (data.IsEmpty)
            {
                continue;
            }

            if (data.Length < 10)
            {
                throw new InvalidDataException($"Glyph {glyph} is truncated.");
            }

            if (FontData.Int16(data, 0) < 0)
            {
                _components.Add(glyph, ReadComponents(data, glyph, glyphCount));
            }
        }
    }

    internal ReadOnlyMemory<byte> Data(int glyph) => _glyf[_offsets[glyph].._offsets[glyph + 1]];

    internal IReadOnlyList<ushort> Components(int glyph) => _components.TryGetValue(glyph, out var components) ? components : [];

    private static ushort[] ReadComponents(ReadOnlyMemory<byte> data, int glyph, int glyphCount)
    {
        const int ArgumentsAreWords = 0x0001, HasScale = 0x0008, MoreComponents = 0x0020, HasXAndYScale = 0x0040, HasMatrix = 0x0080;

        var components = new List<ushort>();
        var position = 10;
        int flags;
        do
        {
            var header = FontData.Slice(data, position, 4, $"composite glyph {glyph}");
            flags = FontData.UInt16(header, 0);
            var component = FontData.UInt16(header, 2);
            if (component >= glyphCount)
            {
                throw new InvalidDataException($"Glyph {glyph} references a missing component glyph.");
            }

            components.Add(component);
            var arguments = (flags & ArgumentsAreWords) != 0 ? 4 : 2;
            var transform = (flags & HasScale) != 0 ? 2
                : (flags & HasXAndYScale) != 0 ? 4
                : (flags & HasMatrix) != 0 ? 8
                : 0;
            FontData.Slice(data, position + 4, arguments + transform, $"composite glyph {glyph}");
            position += 4 + arguments + transform;
        }
        while ((flags & MoreComponents) != 0);

        return [.. components];
    }
}
