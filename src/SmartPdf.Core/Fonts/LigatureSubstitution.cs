namespace SmartPdf.Core.Fonts;

/// <summary>Replaces a glyph sequence with a ligature (<c>GSUB</c> lookup type 4).</summary>
internal sealed class LigatureSubstitution : LayoutSubtable
{
    private readonly Ligature[][] _sets;

    private LigatureSubstitution(CoverageTable coverage, Ligature[][] sets)
        : base(coverage) => _sets = sets;

    internal static LigatureSubstitution? Parse(LayoutReader reader, int offset)
    {
        if (reader.UInt16(offset) != 1)
        {
            return null;
        }

        var coverage = CoverageTable.Parse(reader, offset + reader.UInt16(offset + 2));
        var setOffsets = reader.CountedArray(offset + 4);
        var sets = new Ligature[setOffsets.Length][];
        for (var i = 0; i < setOffsets.Length; i++)
        {
            var set = offset + setOffsets[i];
            var ligatureOffsets = reader.CountedArray(set);
            var ligatures = new List<Ligature>(ligatureOffsets.Length);
            foreach (var ligatureOffset in ligatureOffsets)
            {
                var ligature = set + ligatureOffset;
                var componentCount = reader.UInt16(ligature + 2);
                if (componentCount > 0)
                {
                    ligatures.Add(new Ligature(reader.UInt16(ligature), reader.UInt16Array(ligature + 4, componentCount - 1)));
                }
            }

            sets[i] = [.. ligatures];
        }

        return new LigatureSubstitution(coverage, sets);
    }

    /// <summary>Gets the ligatures that start with a glyph, in order of preference.</summary>
    internal Ligature[] StartingWith(ushort glyphId)
    {
        var index = Coverage.IndexOf(glyphId);
        return index >= 0 && index < _sets.Length ? _sets[index] : [];
    }
}
