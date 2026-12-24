using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Text;

/// <summary>Applies <c>GSUB</c>, <c>GPOS</c> and <c>kern</c> data to the glyphs of one run.</summary>
internal sealed class LookupEngine(TrueTypeFont font, List<ShapingGlyph> glyphs)
{
    private const int IgnoreBaseGlyphs = 0x2;
    private const int IgnoreLigatures = 0x4;
    private const int IgnoreMarks = 0x8;
    private const int UseMarkFilteringSet = 0x10;
    private const int MaxNesting = 6;

    private readonly GdefTable? _gdef = font.LayoutTables.Gdef;
    private int _ligatures;
    private (int End, int Found) _nonMark = (0, -1);
    private int _contextBudget = 1024 + (16 * glyphs.Count);

    /// <summary>
    /// Applies one <c>GSUB</c> lookup to the whole run, or only to the glyphs of one joining form.
    /// </summary>
    internal void Substitute(LayoutTable gsub, LayoutLookup lookup, JoiningForm form)
    {
        for (var index = 0; index < glyphs.Count; index++)
        {
            if ((form == JoiningForm.None || glyphs[index].Form == form) && !Skips(glyphs[index], lookup))
            {
                index = Math.Max(index, SubstituteAt(gsub, lookup, index, depth: 0));
            }
        }
    }

    /// <summary>Applies one <c>GPOS</c> lookup to the whole run.</summary>
    internal void Position(LayoutTable gpos, LayoutLookup lookup)
    {
        for (var index = 0; index < glyphs.Count; index++)
        {
            if (!Skips(glyphs[index], lookup))
            {
                index = Math.Max(index, PositionAt(gpos, lookup, index, depth: 0));
            }
        }
    }

    // Applies the first subtable that matches at a glyph. Returns the index of the last glyph it used up, or -1.
    private int SubstituteAt(LayoutTable gsub, LayoutLookup lookup, int index, int depth)
    {
        foreach (var subtable in lookup.Subtables)
        {
            if ((subtable is SingleSubstitution single && Replace(single, index))
                || (subtable is LigatureSubstitution ligature && Ligate(ligature, lookup, index)))
            {
                return index;
            }

            if (subtable is ChainContext context && Match(context, lookup, index) is { } input)
            {
                return ApplyContext(gsub, context, input, depth, substitute: true);
            }
        }

        return -1;
    }

    private int PositionAt(LayoutTable gpos, LayoutLookup lookup, int index, int depth)
    {
        var glyph = glyphs[index];
        foreach (var subtable in lookup.Subtables)
        {
            if (subtable is SinglePositioning single && single.TryGetValue(glyph.GlyphId, out var value))
            {
                Adjust(glyph, value);
                return index;
            }

            if (subtable is MarkAttachmentPositioning attachment && Attach(attachment, lookup, index))
            {
                return index;
            }

            if (subtable is PairPositioning pair
                && Next(index, lookup) is var next and >= 0
                && pair.TryGetValues(glyph.GlyphId, glyphs[next].GlyphId, out var first, out var second))
            {
                Adjust(glyph, first);
                Adjust(glyphs[next], second);

                // The second glyph starts the next pair, unless this pair also adjusted it.
                return pair.AdjustsSecond ? next : next - 1;
            }

            if (subtable is ChainContext context && Match(context, lookup, index) is { } input)
            {
                return ApplyContext(gpos, context, input, depth, substitute: false);
            }
        }

        return -1;
    }

    // The positions of the input glyphs, or null when the glyphs around this one do not match the context.
    private List<int>? Match(ChainContext context, LayoutLookup lookup, int index)
    {
        if (context.Input[0].IndexOf(glyphs[index].GlyphId) < 0)
        {
            return null;
        }

        var input = new List<int>(context.Input.Length) { index };
        var position = index;
        foreach (var coverage in context.Input.AsSpan(1))
        {
            position = Next(position, lookup);
            if (position < 0 || coverage.IndexOf(glyphs[position].GlyphId) < 0)
            {
                return null;
            }

            input.Add(position);
        }

        foreach (var coverage in context.Lookahead)
        {
            position = Next(position, lookup);
            if (position < 0 || coverage.IndexOf(glyphs[position].GlyphId) < 0)
            {
                return null;
            }
        }

        position = index;
        foreach (var coverage in context.Backtrack)
        {
            position = Previous(position, lookup);
            if (position < 0 || coverage.IndexOf(glyphs[position].GlyphId) < 0)
            {
                return null;
            }
        }

        return input;
    }

    // Applies the nested lookups of a matched context and returns the index of the last input glyph.
    private int ApplyContext(LayoutTable table, ChainContext context, List<int> input, int depth, bool substitute)
    {
        var end = input[^1];
        foreach (var (position, lookupIndex) in context.Lookups)
        {
            // A broken font may nest contexts without end.
            if (depth >= MaxNesting || _contextBudget-- <= 0)
            {
                break;
            }

            if (position >= input.Count || lookupIndex >= table.Lookups.Length || input[position] >= glyphs.Count)
            {
                continue;
            }

            var count = glyphs.Count;
            var lookup = table.Lookups[lookupIndex];
            _ = substitute
                ? SubstituteAt(table, lookup, input[position], depth + 1)
                : PositionAt(table, lookup, input[position], depth + 1);

            // A nested ligature removes glyphs behind its first one.
            var removed = count - glyphs.Count;
            for (var i = position + 1; i < input.Count; i++)
            {
                input[i] -= removed;
            }

            end -= removed;
        }

        return end;
    }

    /// <summary>Moves attached marks along with the glyphs they are attached to, after all positioning.</summary>
    internal void FinishAttachments(bool rightToLeft)
    {
        // The sum of the advances before each glyph, so that long runs of marks stay cheap.
        var positions = new int[glyphs.Count + 1];
        for (var index = 0; index < glyphs.Count; index++)
        {
            positions[index + 1] = positions[index] + glyphs[index].AdvanceX;
        }

        // A mark is always attached to an earlier glyph, which is therefore finished first.
        for (var index = 0; index < glyphs.Count; index++)
        {
            var glyph = glyphs[index];
            var target = glyph.AttachedTo;
            if (target < 0)
            {
                continue;
            }

            glyph.OffsetX += glyphs[target].OffsetX;
            glyph.OffsetY += glyphs[target].OffsetY;

            // Left to right the mark is drawn after its target, right to left before it.
            glyph.OffsetX += rightToLeft
                ? positions[index + 1] - positions[target + 1]
                : positions[target] - positions[index];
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

    private bool Attach(MarkAttachmentPositioning attachment, LayoutLookup lookup, int index)
    {
        var mark = glyphs[index];
        if (!attachment.Covers(mark.GlyphId))
        {
            return false;
        }

        var target = attachment.Kind == MarkAttachmentKind.Mark ? PreviousMark(index, lookup) : PreviousNonMark(index);
        if (target < 0)
        {
            return false;
        }

        var component = 0;
        if (attachment.Kind == MarkAttachmentKind.Ligature)
        {
            var count = attachment.ComponentCount(glyphs[target].GlyphId);
            var followsComponent = mark.LigatureId != 0 && mark.LigatureId == glyphs[target].LigatureId && mark.LigatureComponent > 0;
            component = followsComponent ? Math.Min(mark.LigatureComponent, count) - 1 : count - 1;
        }

        if (!attachment.TryGetOffset(mark.GlyphId, glyphs[target].GlyphId, component, out var x, out var y))
        {
            return false;
        }

        (mark.OffsetX, mark.OffsetY, mark.AttachedTo) = (x, y, target);
        return true;
    }

    // The last glyph before an index that is not a mark, or -1. It continues where the last call stopped, so
    // that a long run of marks is scanned once per lookup.
    private int PreviousNonMark(int index)
    {
        var (end, found) = index >= _nonMark.End ? _nonMark : (End: 0, Found: -1);
        for (var i = end; i < index; i++)
        {
            if (!IsMark(glyphs[i]))
            {
                found = i;
            }
        }

        _nonMark = (index, found);
        return found;
    }

    // The mark before, if both belong to the same base or ligature component.
    private int PreviousMark(int index, LayoutLookup lookup)
    {
        // The flags that ignore whole glyph classes do not apply here.
        var filtered = lookup with { Flags = lookup.Flags & ~(IgnoreBaseGlyphs | IgnoreLigatures | IgnoreMarks) };
        var previous = Previous(index, filtered);
        if (previous < 0 || !IsMark(glyphs[previous]))
        {
            return -1;
        }

        var (mark, other) = (glyphs[index], glyphs[previous]);
        var together = mark.LigatureId == other.LigatureId
            ? mark.LigatureId == 0 || mark.LigatureComponent == other.LigatureComponent
            : (mark.LigatureId > 0 && mark.LigatureComponent == 0) || (other.LigatureId > 0 && other.LigatureComponent == 0);
        return together ? previous : -1;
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

    // The previous glyph the lookup does not skip, or -1.
    private int Previous(int index, LayoutLookup lookup)
    {
        var previous = index - 1;
        while (previous >= 0 && Skips(glyphs[previous], lookup))
        {
            previous--;
        }

        return previous;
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
                NumberComponents(index, components);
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

    // Remembers which component every skipped mark follows, for mark-to-ligature attachment. A ligature of
    // marks only, or of a base and marks, has no components to attach to.
    private void NumberComponents(int index, List<int> components)
    {
        if (components.TrueForAll(i => IsMark(glyphs[i])))
        {
            return;
        }

        var id = ++_ligatures;
        glyphs[index].LigatureId = id;
        glyphs[index].LigatureComponent = 0;
        var component = 1;
        for (var i = index + 1; i < components[^1]; i++)
        {
            if (component <= components.Count && i == components[component - 1])
            {
                component++;
            }
            else
            {
                (glyphs[i].LigatureId, glyphs[i].LigatureComponent) = (id, component);
            }
        }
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
