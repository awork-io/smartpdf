using SmartPdf.Core.Document;

namespace SmartPdf.Core.Layout;

/// <summary>A wrapped heading or paragraph. It can be cut between lines.</summary>
internal sealed record MeasuredText : MeasuredBlock
{
    internal required StructureRole Role { get; init; }

    internal required ResolvedStyle Style { get; init; }

    internal ResolvedFont? Font { get; init; }

    /// <summary>The element of the text, if it is not the one of its node.</summary>
    internal StructureTag? Tag { get; init; }

    /// <summary>The bookmark of a heading.</summary>
    internal string? OutlineTitle { get; init; }

    internal required IReadOnlyList<LineFragment> Lines { get; init; }

    /// <summary>The fewest lines that may stay at the bottom of a page.</summary>
    internal int Orphans { get; init; } = 1;

    /// <summary>The fewest lines that may go to the next page.</summary>
    internal int Widows { get; init; } = 1;

    internal override double Height => Lines.Sum(static l => l.Height);

    internal override Fragment Place(double x, double y)
    {
        var lines = new List<LineFragment>(Lines.Count);
        var top = y;
        foreach (var line in Lines)
        {
            lines.Add(line with { Spans = [.. line.Spans.Select(s => s with { X = x + s.X, Baseline = top + s.Baseline })] });
            top += line.Height;
        }

        return new TextFragment
        {
            NodePath = Path,
            Kind = Kind,
            Bounds = new LayoutRect { X = x, Y = y, Width = Width, Height = Height },
            BreakReason = Reason,
            Overflow = Overflow,
            Role = Role,
            Tag = Tag,
            OutlineTitle = OutlineTitle,
            Style = Style,
            Font = Font,
            Lines = lines,
        };
    }

    protected override MeasuredSplit SplitContent(double available, bool force)
    {
        var count = 0;
        var height = 0.0;
        while (count < Lines.Count && height + Lines[count].Height <= available + Tolerance)
        {
            height += Lines[count++].Height;
        }

        if (count < Lines.Count)
        {
            var allowed = Math.Min(count, Lines.Count - Widows);
            if (allowed >= Orphans)
            {
                count = allowed;
            }
            else if (!force)
            {
                // The paragraph moves as a whole. On an empty page it keeps what fits instead.
                return new MeasuredSplit(First: null, this);
            }
        }

        var overflow = Overflow;
        if (count == 0)
        {
            if (!force || Lines.Count == 0)
            {
                return base.SplitContent(available, force);
            }

            count = 1;
            overflow = true;
        }

        var first = this with { Lines = [.. Lines.Take(count)], Overflow = overflow };
        var rest = count == Lines.Count
            ? null
            : this with { Lines = [.. Lines.Skip(count)], Reason = BreakReason.Continued, BreakBefore = false, Overflow = false };
        return new MeasuredSplit(first, rest);
    }
}
