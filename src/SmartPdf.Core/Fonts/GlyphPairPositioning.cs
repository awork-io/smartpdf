namespace SmartPdf.Core.Fonts;

/// <summary>Pair adjustment format 1: values for listed glyph pairs.</summary>
internal sealed class GlyphPairPositioning : PairPositioning
{
    // The records of each first glyph, sorted by second glyph.
    private readonly ReadOnlyMemory<byte>[] _sets;

    private GlyphPairPositioning(CoverageTable coverage, int firstFormat, int secondFormat, ReadOnlyMemory<byte>[] sets)
        : base(coverage, firstFormat, secondFormat) => _sets = sets;

    internal static GlyphPairPositioning Parse(LayoutReader reader, int offset)
    {
        var coverage = CoverageTable.Parse(reader, offset + reader.UInt16(offset + 2));
        var firstFormat = reader.UInt16(offset + 4);
        var secondFormat = reader.UInt16(offset + 6);
        var recordSize = 2 + ValueRecord.Size(firstFormat) + ValueRecord.Size(secondFormat);
        var setOffsets = reader.CountedArray(offset + 8);
        var sets = new ReadOnlyMemory<byte>[setOffsets.Length];
        for (var i = 0; i < sets.Length; i++)
        {
            var set = offset + setOffsets[i];
            sets[i] = reader.Slice(set + 2, (long)reader.UInt16(set) * recordSize);
        }

        return new GlyphPairPositioning(coverage, firstFormat, secondFormat, sets);
    }

    internal override bool TryGetValues(ushort first, ushort second, out ValueRecord firstValue, out ValueRecord secondValue)
    {
        firstValue = default;
        secondValue = default;
        var index = Coverage.IndexOf(first);
        if (index < 0 || index >= _sets.Length)
        {
            return false;
        }

        var records = _sets[index];
        var size = 2 + RecordSize;
        for (int low = 0, high = (records.Length / size) - 1; low <= high;)
        {
            var middle = (low + high) >> 1;
            var glyph = FontData.UInt16(records, middle * size);
            if (second < glyph)
            {
                high = middle - 1;
            }
            else if (second > glyph)
            {
                low = middle + 1;
            }
            else
            {
                Read(records, (middle * size) + 2, out firstValue, out secondValue);
                return true;
            }
        }

        return false;
    }
}
