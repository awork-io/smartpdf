namespace SmartPdf.Core.Layout;

/// <summary>Blocks below each other: a box, a column or the page body.</summary>
internal sealed record MeasuredStack : MeasuredBlock
{
    internal required IReadOnlyList<MeasuredBlock> Children { get; init; }

    internal double Gap { get; init; }

    internal Spacing Margin { get; init; }

    /// <summary>Padding plus border.</summary>
    internal Spacing Padding { get; init; }

    internal BoxDecoration Decoration { get; init; } = BoxDecoration.None;

    internal double? FixedHeight { get; init; }

    internal StructureTag? Tag { get; init; }

    /// <summary>A page break follows the last child.</summary>
    internal bool BreakAfter { get; init; }

    internal override double Height => Margin.Vertical + (FixedHeight ?? (Padding.Vertical + ContentHeight));

    internal override bool BreaksBefore => BreakBefore || (FixedHeight is null && Children.Count > 0 && Children[0].BreaksBefore);

    internal override bool BreaksAfter => FixedHeight is null && (BreakAfter || (Children.Count > 0 && Children[^1].BreaksAfter));

    internal override bool HasBreakInside => FixedHeight is null
        && Enumerable.Range(0, Children.Count).Any(i => Children[i].HasBreakInside || (i > 0 && StartsPage(i)));

    private double ContentHeight => Children.Sum(static c => c.Height) + (Gap * Math.Max(0, Children.Count - 1));

    internal override Fragment Place(double x, double y)
    {
        var (left, top) = (x + Margin.Left, y + Margin.Top);
        var children = new List<Fragment>(Children.Count);
        var childY = top + Padding.Top;
        foreach (var child in Children)
        {
            children.Add(child.Place(left + Padding.Left, childY));
            childY += child.Height + Gap;
        }

        return new BoxFragment
        {
            NodePath = Path,
            Kind = Kind,
            Bounds = new LayoutRect { X = left, Y = top, Width = Width - Margin.Horizontal, Height = Height - Margin.Vertical },
            BreakReason = Reason,
            Overflow = Overflow || (FixedHeight is { } height && Padding.Vertical + ContentHeight > height + Tolerance),
            Decoration = Decoration,
            Tag = Tag,
            Children = children,
        };
    }

    protected override MeasuredSplit SplitContent(double available, bool force)
    {
        if (FixedHeight is not null || Children.Count == 0)
        {
            return base.SplitContent(available, force);
        }

        var inner = available - Margin.Vertical - Padding.Vertical;
        var placed = new List<MeasuredBlock>();
        var rest = new List<MeasuredBlock>();
        var used = 0.0;
        var brokenByRequest = false;

        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            var gap = placed.Count > 0 ? Gap : 0;
            if (placed.Count > 0 && StartsPage(i))
            {
                rest.Add(child with { Reason = BreakReason.BreakBefore });
                rest.AddRange(Children.Skip(i + 1));
                brokenByRequest = true;
                break;
            }

            var split = child.Split(inner - used - gap, force && placed.Count == 0);
            if (split.First is null)
            {
                // White space that does not fit ends the page and is not carried over.
                if (child is MeasuredSpacer)
                {
                    rest.AddRange(Children.Skip(i + 1));
                }
                else
                {
                    rest.Add(child with { Reason = child.KeepTogether ? BreakReason.KeepTogether : BreakReason.Overflow });
                    rest.AddRange(Children.Skip(i + 1));
                }

                break;
            }

            placed.Add(split.First);
            used += gap + split.First.Height;
            if (split.Rest is not null)
            {
                rest.Add(split.Rest);
                rest.AddRange(Children.Skip(i + 1));
                return Result(placed, rest);
            }
        }

        if (rest.Count > 0 && !brokenByRequest && !MoveKeptBlocks(placed, rest, force))
        {
            return new MeasuredSplit(First: null, this);
        }

        return placed.Count == 0 && rest.Count > 0 ? new MeasuredSplit(First: null, this) : Result(placed, rest);
    }

    // Whether the child at this position asks for a new page, itself or through the block before it.
    private bool StartsPage(int i) => Children[i].BreaksBefore || (i > 0 && Children[i - 1].BreaksAfter);

    // Takes blocks that must stay with the next one along to the next page. False: the whole stack has to move.
    private static bool MoveKeptBlocks(List<MeasuredBlock> placed, List<MeasuredBlock> rest, bool force)
    {
        var keep = placed.Count;
        while (keep > 0 && (placed[keep - 1].KeepWithNext || placed[keep - 1].Kind == "heading"))
        {
            keep--;
        }

        if (keep == placed.Count)
        {
            return true;
        }

        if (keep == 0)
        {
            // Alone on a page, keeping them together is impossible; place them as they are.
            return force;
        }

        rest.InsertRange(0, placed.Skip(keep).Select(static (block, i) => i == 0 ? block with { Reason = BreakReason.KeepWithNext } : block));
        placed.RemoveRange(keep, placed.Count - keep);
        return true;
    }

    private MeasuredSplit Result(List<MeasuredBlock> placed, List<MeasuredBlock> rest) => new(
        this with { Children = placed },
        rest.Count == 0 ? null : this with { Children = rest, Reason = BreakReason.Continued, BreakBefore = false, Overflow = false });
}
