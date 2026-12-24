namespace SmartPdf.Core.Fonts;

/// <summary>Pair adjustment format 2: values for pairs of glyph classes.</summary>
internal sealed class ClassPairPositioning : PairPositioning
{
    private readonly ClassDefTable _firstClasses;
    private readonly ClassDefTable _secondClasses;
    private readonly int _firstClassCount;
    private readonly int _secondClassCount;
    private readonly ReadOnlyMemory<byte> _records;

    private ClassPairPositioning(
        CoverageTable coverage,
        int firstFormat,
        int secondFormat,
        ClassDefTable firstClasses,
        ClassDefTable secondClasses,
        int firstClassCount,
        int secondClassCount,
        ReadOnlyMemory<byte> records)
        : base(coverage, firstFormat, secondFormat)
    {
        _firstClasses = firstClasses;
        _secondClasses = secondClasses;
        _firstClassCount = firstClassCount;
        _secondClassCount = secondClassCount;
        _records = records;
    }

    internal static ClassPairPositioning Parse(LayoutReader reader, int offset)
    {
        var coverage = CoverageTable.Parse(reader, offset + reader.UInt16(offset + 2));
        var firstFormat = reader.UInt16(offset + 4);
        var secondFormat = reader.UInt16(offset + 6);
        var firstClasses = ClassDefTable.Parse(reader, offset + reader.UInt16(offset + 8));
        var secondClasses = ClassDefTable.Parse(reader, offset + reader.UInt16(offset + 10));
        var firstClassCount = reader.UInt16(offset + 12);
        var secondClassCount = reader.UInt16(offset + 14);
        var size = ValueRecord.Size(firstFormat) + ValueRecord.Size(secondFormat);
        var records = reader.Slice(offset + 16, (long)firstClassCount * secondClassCount * size);

        return new ClassPairPositioning(
            coverage, firstFormat, secondFormat, firstClasses, secondClasses, firstClassCount, secondClassCount, records);
    }

    internal override bool TryGetValues(ushort first, ushort second, out ValueRecord firstValue, out ValueRecord secondValue)
    {
        firstValue = default;
        secondValue = default;
        if (Coverage.IndexOf(first) < 0)
        {
            return false;
        }

        var firstClass = _firstClasses.ClassOf(first);
        var secondClass = _secondClasses.ClassOf(second);
        if (firstClass >= _firstClassCount || secondClass >= _secondClassCount)
        {
            return false;
        }

        // A zero entry still matches, so later subtables are not tried.
        Read(_records, ((firstClass * _secondClassCount) + secondClass) * RecordSize, out firstValue, out secondValue);
        return true;
    }
}
