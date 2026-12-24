namespace SmartPdf.Core.Fonts;

/// <summary>
/// Applies other lookups to a glyph sequence in a given context: chained sequence context format 3
/// (<c>GSUB</c> lookup type 6, <c>GPOS</c> lookup type 8). The coverage is that of the first input glyph.
/// </summary>
internal sealed class ChainContext : LayoutSubtable
{
    private ChainContext(CoverageTable[] backtrack, CoverageTable[] input, CoverageTable[] lookahead, SequenceLookup[] lookups)
        : base(input[0])
    {
        Backtrack = backtrack;
        Input = input;
        Lookahead = lookahead;
        Lookups = lookups;
    }

    /// <summary>The glyphs before the input, the nearest first.</summary>
    internal CoverageTable[] Backtrack { get; }

    /// <summary>The glyphs the lookups apply to.</summary>
    internal CoverageTable[] Input { get; }

    /// <summary>The glyphs after the input.</summary>
    internal CoverageTable[] Lookahead { get; }

    internal SequenceLookup[] Lookups { get; }

    internal static ChainContext? Parse(LayoutReader reader, int offset)
    {
        // Formats 1 and 2 are not supported.
        if (reader.UInt16(offset) != 3)
        {
            return null;
        }

        var position = offset + 2;
        var backtrack = ParseCoverages(reader, offset, ref position);
        var input = ParseCoverages(reader, offset, ref position);
        var lookahead = ParseCoverages(reader, offset, ref position);
        if (input.Length == 0)
        {
            return null;
        }

        var count = reader.UInt16(position);
        reader.Charge(count);
        var lookups = new SequenceLookup[count];
        for (var i = 0; i < count; i++)
        {
            var record = position + 2 + (4 * i);
            lookups[i] = new SequenceLookup(reader.UInt16(record), reader.UInt16(record + 2));
        }

        return new ChainContext(backtrack, input, lookahead, lookups);
    }

    // A count and that many coverage offsets, relative to the subtable.
    private static CoverageTable[] ParseCoverages(LayoutReader reader, int offset, ref int position)
    {
        var offsets = reader.CountedArray(position);
        position += 2 + (2 * offsets.Length);
        var coverages = new CoverageTable[offsets.Length];
        for (var i = 0; i < offsets.Length; i++)
        {
            coverages[i] = CoverageTable.Parse(reader, offset + offsets[i]);
        }

        return coverages;
    }
}
