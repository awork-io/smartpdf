using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Text;

/// <summary>Applies <c>GSUB</c>, <c>GPOS</c> and <c>kern</c> data to the glyphs of one run.</summary>
internal sealed class LookupEngine(TrueTypeFont font, List<ShapingGlyph> glyphs)
{
    private const int IgnoreBaseGlyphs = 0x2;
    private const int IgnoreLigatures = 0x4;
    private const int IgnoreMarks = 0x8;
    private const int UseMarkFilteringSet = 0x10;

    private readonly GdefTable? _gdef = font.LayoutTables.Gdef;

    /// <summary>Applies one <c>GSUB</c> lookup to the whole run.</summary>
    internal void Substitute(LayoutLookup lookup)
    {
        for (var index = 0; index < glyphs.Count; index++)
        {
            if (Skips(glyphs[index], lookup))
            {
                continue;
            }

            foreach (var subtable in lookup.Subtables)
            {
                var applied = subtable switch
                {
                    SingleSubstitution single => Replace(single, index),
                    LigatureSubstitution ligature => Ligate(ligature, lookup, index),
                    _ => false,
                };

                if (applied)
                {
                    break;
                }
            }
        }
    }

    /// <summary>Applies one <c>GPOS</c> lookup to the whole run.</summary>
    internal void Position(LayoutLookup lookup)
    {
        for (var index = 0; index < glyphs.Count; index++)
        {
            var glyph = glyphs[index];
            if (Skips(glyph, lookup))
            {
                continue;
            }

            foreach (var subtable in lookup.Subtables)
            {
                if (subtable is SinglePositioning single && single.TryGetValue(glyph.GlyphId, out var value))
                {
                    Adjust(glyph, value);
                    break;
                }

                if (subtable is PairPositioning pair
                    && Next(index, lookup) is var next and >= 0
                    && pair.TryGetValues(glyph.GlyphId, glyphs[next].GlyphId, out var first, out var second))
                {
                    Adjust(glyph, first);
                    Adjust(glyphs[next], second);

                    // The second glyph starts the next pair, unless this pair also adjusted it.
                    index = pair.AdjustsSecond ? next : next - 1;
                    break;
                }
            }
        }
    }

    /// <summary>Applies legacy kerning, split over both glyphs of a pair as HarfBuzz does.</summary>
    internal void Kern(KerningTable kerning)
    {
        var lookup = new LayoutLookup(IgnoreMarks, 0, []);
        for (var index = 0; index < glyphs.Count; index++)
        {
            if (Skips(glyphs[index], lookup) || Next(index, lookup) is not (var next and >= 0))
            {
                continue;
            }

            var value = kerning.Get(glyphs[index].GlyphId, glyphs[next].GlyphId);
            var half = value >> 1;
            glyphs[index].AdvanceX += half;
            glyphs[next].AdvanceX += value - half;
            glyphs[next].OffsetX += value - half;
        }
    }

    /// <summary>Whether a glyph is a combining mark, by <c>GDEF</c> or else by its character.</summary>
    internal bool IsMark(ShapingGlyph glyph) =>
        _gdef?.GlyphClasses is { } classes ? classes.ClassOf(glyph.GlyphId) == 3 : glyph.IsCombining;

    private static void Adjust(ShapingGlyph glyph, ValueRecord value)
    {
        glyph.OffsetX += value.XPlacement;
        glyph.OffsetY += value.YPlacement;
        glyph.AdvanceX += value.XAdvance;
    }

    private bool Skips(ShapingGlyph glyph, LayoutLookup lookup)
    {
        if (IsMark(glyph))
        {
            if ((lookup.Flags & IgnoreMarks) != 0)
            {
                return true;
            }

            if ((lookup.Flags & UseMarkFilteringSet) != 0)
            {
                var sets = _gdef?.MarkGlyphSets ?? [];
                return lookup.MarkFilteringSet >= sets.Length || sets[lookup.MarkFilteringSet].IndexOf(glyph.GlyphId) < 0;
            }

            var attachmentType = lookup.Flags >> 8;
            return attachmentType != 0 && (_gdef?.MarkAttachClasses.ClassOf(glyph.GlyphId) ?? 0) != attachmentType;
        }

        return _gdef?.GlyphClasses?.ClassOf(glyph.GlyphId) switch
        {
            1 => (lookup.Flags & IgnoreBaseGlyphs) != 0,
            2 => (lookup.Flags & IgnoreLigatures) != 0,
            _ => false,
        };
    }

    // The next glyph the lookup does not skip, or -1.
    private int Next(int index, LayoutLookup lookup)
    {
        for (var next = index + 1; next < glyphs.Count; next++)
        {
            if (!Skips(glyphs[next], lookup))
            {
                return next;
            }
        }

        return -1;
    }

    private bool Replace(SingleSubstitution substitution, int index)
    {
        // A broken font may name a glyph it does not have.
        if (!substitution.TrySubstitute(glyphs[index].GlyphId, out var substitute) || substitute >= font.GlyphCount)
        {
            return false;
        }

        glyphs[index].GlyphId = substitute;
        return true;
    }

    private bool Ligate(LigatureSubstitution substitution, LayoutLookup lookup, int index)
    {
        foreach (var ligature in substitution.StartingWith(glyphs[index].GlyphId))
        {
            if (ligature.GlyphId < font.GlyphCount && Match(ligature, lookup, index) is { } components)
            {
                MergeClusters(index, components.Count == 0 ? index : components[^1]);
                glyphs[index].GlyphId = ligature.GlyphId;

                // Skipped marks stay behind the ligature, in its cluster.
                for (var i = components.Count - 1; i >= 0; i--)
                {
                    glyphs.RemoveAt(components[i]);
                }

                return true;
            }
        }

        return false;
    }

    // The positions of the components after the first one, or null when they do not follow.
    private List<int>? Match(Ligature ligature, LayoutLookup lookup, int index)
    {
        var positions = new List<int>(ligature.Components.Length);
        foreach (var component in ligature.Components)
        {
            index = Next(index, lookup);
            if (index < 0 || glyphs[index].GlyphId != component)
            {
                return null;
            }

            positions.Add(index);
        }

        return positions;
    }

    // Clusters only grow, so the text of a ligature and of the marks inside it stays in one piece.
    private void MergeClusters(int first, int last)
    {
        var cluster = glyphs[first].Cluster;
        var end = glyphs[last].Cluster;
        for (var i = first + 1; i < glyphs.Count && (i <= last || glyphs[i].Cluster == end); i++)
        {
            glyphs[i].Cluster = cluster;
        }
    }
}
