namespace SmartPdf.Core.Fonts;

/// <summary>Adjusts a pair of glyphs, such as kerning (<c>GPOS</c> lookup type 2).</summary>
/// <param name="coverage">The first glyphs of the pairs.</param>
/// <param name="firstFormat">Value format of the first glyph.</param>
/// <param name="secondFormat">Value format of the second glyph.</param>
internal abstract class PairPositioning(CoverageTable coverage, int firstFormat, int secondFormat) : LayoutSubtable(coverage)
{
    /// <summary>A second glyph with its own adjustment cannot start the next pair.</summary>
    internal bool AdjustsSecond => SecondFormat != 0;

    protected int FirstFormat { get; } = firstFormat;

    protected int SecondFormat { get; } = secondFormat;

    protected int RecordSize => ValueRecord.Size(FirstFormat) + ValueRecord.Size(SecondFormat);

    internal abstract bool TryGetValues(ushort first, ushort second, out ValueRecord firstValue, out ValueRecord secondValue);

    protected void Read(ReadOnlyMemory<byte> data, int offset, out ValueRecord firstValue, out ValueRecord secondValue)
    {
        firstValue = ValueRecord.Read(data, offset, FirstFormat);
        secondValue = ValueRecord.Read(data, offset + ValueRecord.Size(FirstFormat), SecondFormat);
    }
}
