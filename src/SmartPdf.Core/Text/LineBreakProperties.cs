namespace SmartPdf.Core.Text;

/// <summary>What UAX #14 needs to know about one code point, as packed in <see cref="LineBreakTable"/>.</summary>
internal readonly record struct LineBreakProperties(ushort Value)
{
    internal LineBreakClass Class => (LineBreakClass)(Value & 0x3F);

    /// <summary>Gets whether East_Asian_Width is Fullwidth, Wide or Halfwidth.</summary>
    internal bool IsEastAsian => (Value & 0x40) != 0;

    internal bool IsInitialQuote => (Value & 0x80) != 0;

    internal bool IsFinalQuote => (Value & 0x100) != 0;

    internal bool IsUnassignedPictographic => (Value & 0x200) != 0;

    internal static LineBreakProperties Of(int codePoint) => new(LineBreakTable.Lookup(codePoint));
}
