namespace SmartPdf.Core.Fonts;

/// <summary>Adjusts one glyph (<c>GPOS</c> lookup type 1).</summary>
internal sealed class SinglePositioning : LayoutSubtable
{
    // Format 1 has one value for all covered glyphs, format 2 one value per glyph.
    private readonly ValueRecord[] _values;
    private readonly bool _shared;

    private SinglePositioning(CoverageTable coverage, ValueRecord[] values, bool shared)
        : base(coverage)
    {
        _values = values;
        _shared = shared;
    }

    internal static SinglePositioning Parse(LayoutReader reader, int offset)
    {
        var shared = reader.UInt16(offset) == 1;
        var coverage = CoverageTable.Parse(reader, offset + reader.UInt16(offset + 2));
        var format = reader.UInt16(offset + 4);
        var count = shared ? 1 : reader.UInt16(offset + 6);
        var size = ValueRecord.Size(format);
        var data = reader.Slice(offset + (shared ? 6 : 8), (long)count * size);
        reader.Charge(count);

        var values = new ValueRecord[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = ValueRecord.Read(data, i * size, format);
        }

        return new SinglePositioning(coverage, values, shared);
    }

    internal bool TryGetValue(ushort glyphId, out ValueRecord value)
    {
        var index = Coverage.IndexOf(glyphId);
        if (index >= 0 && _shared)
        {
            index = 0;
        }

        var found = index >= 0 && index < _values.Length;
        value = found ? _values[index] : default;
        return found;
    }
}
