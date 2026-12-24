namespace SmartPdf.Core.Text;

/// <summary>What UAX #29 needs to know about one code point, as packed in <see cref="GraphemeBreakTable"/>.</summary>
internal readonly record struct GraphemeProperties(byte Value)
{
    internal GraphemeBreakClass Class => (GraphemeBreakClass)(Value & 0x0F);

    internal IndicConjunctBreak IndicConjunct => (IndicConjunctBreak)((Value >> 4) & 0x03);

    internal bool IsPictographic => (Value & 0x40) != 0;

    internal static GraphemeProperties Of(int codePoint) => new(GraphemeBreakTable.Lookup(codePoint));
}
