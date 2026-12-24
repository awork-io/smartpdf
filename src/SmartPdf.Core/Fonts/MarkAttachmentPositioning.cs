namespace SmartPdf.Core.Fonts;

/// <summary>
/// Attaches marks to base glyphs, ligature components or other marks (<c>GPOS</c> lookup types 4, 5 and 6).
/// The coverage lists the marks.
/// </summary>
internal sealed class MarkAttachmentPositioning : LayoutSubtable
{
    private readonly CoverageTable _targets;
    private readonly MarkRecord[] _marks;

    // Per target glyph, per component (one except for ligatures), per mark class.
    private readonly Anchor?[][][] _anchors;

    private MarkAttachmentPositioning(
        MarkAttachmentKind kind, CoverageTable coverage, CoverageTable targets, MarkRecord[] marks, Anchor?[][][] anchors)
        : base(coverage)
    {
        Kind = kind;
        _targets = targets;
        _marks = marks;
        _anchors = anchors;
    }

    internal MarkAttachmentKind Kind { get; }

    internal static MarkAttachmentPositioning? Parse(LayoutReader reader, int offset, MarkAttachmentKind kind)
    {
        if (reader.UInt16(offset) != 1)
        {
            return null;
        }

        var coverage = CoverageTable.Parse(reader, offset + reader.UInt16(offset + 2));
        var targets = CoverageTable.Parse(reader, offset + reader.UInt16(offset + 4));
        var classCount = reader.UInt16(offset + 6);
        var marks = ParseMarks(reader, offset + reader.UInt16(offset + 8), classCount);

        var array = offset + reader.UInt16(offset + 10);
        Anchor?[][][] anchors;
        if (kind == MarkAttachmentKind.Ligature)
        {
            var ligatures = reader.CountedArray(array);
            anchors = new Anchor?[ligatures.Length][][];
            for (var i = 0; i < ligatures.Length; i++)
            {
                anchors[i] = ParseAnchors(reader, array + ligatures[i], classCount);
            }
        }
        else
        {
            anchors = [.. ParseAnchors(reader, array, classCount).Select(static record => new[] { record })];
        }

        return new MarkAttachmentPositioning(kind, coverage, targets, marks, anchors);
    }

    /// <summary>Whether the subtable positions this mark.</summary>
    internal bool Covers(ushort mark) => Coverage.IndexOf(mark) >= 0;

    /// <summary>Gets the number of components of a target glyph, or 0 when it takes no marks.</summary>
    internal int ComponentCount(ushort target)
    {
        var index = _targets.IndexOf(target);
        return index >= 0 && index < _anchors.Length ? _anchors[index].Length : 0;
    }

    /// <summary>Gets the offset that puts the mark's anchor on the anchor of a component of the target.</summary>
    internal bool TryGetOffset(ushort mark, ushort target, int component, out int x, out int y)
    {
        (x, y) = (0, 0);
        var markIndex = Coverage.IndexOf(mark);
        if (markIndex < 0 || markIndex >= _marks.Length || component < 0 || component >= ComponentCount(target))
        {
            return false;
        }

        var record = _marks[markIndex];
        if (_anchors[_targets.IndexOf(target)][component][record.Class] is not { } anchor)
        {
            return false;
        }

        (x, y) = (anchor.X - record.Anchor.X, anchor.Y - record.Anchor.Y);
        return true;
    }

    private static MarkRecord[] ParseMarks(LayoutReader reader, int array, int classCount)
    {
        var count = reader.UInt16(array);
        reader.Charge(count);
        var marks = new MarkRecord[count];
        for (var i = 0; i < count; i++)
        {
            var record = array + 2 + (4 * i);
            var markClass = reader.UInt16(record);
            if (markClass >= classCount)
            {
                throw new InvalidDataException("A mark has an unknown class.");
            }

            marks[i] = new MarkRecord(markClass, Anchor.Parse(reader, array + reader.UInt16(record + 2)));
        }

        return marks;
    }

    // A count, then per record one offset per mark class, relative to the count; 0 means no anchor.
    private static Anchor?[][] ParseAnchors(LayoutReader reader, int array, int classCount)
    {
        var count = reader.UInt16(array);
        var offsetCount = (long)count * classCount;
        if (offsetCount > ushort.MaxValue * 16)
        {
            throw new InvalidDataException("An anchor array is too large.");
        }

        var offsets = reader.UInt16Array(array + 2, (int)offsetCount);
        reader.Charge(count);
        var records = new Anchor?[count][];
        for (var i = 0; i < count; i++)
        {
            records[i] = new Anchor?[classCount];
            for (var markClass = 0; markClass < classCount; markClass++)
            {
                if (offsets[(i * classCount) + markClass] is var offset and not 0)
                {
                    records[i][markClass] = Anchor.Parse(reader, array + offset);
                }
            }
        }

        return records;
    }
}
