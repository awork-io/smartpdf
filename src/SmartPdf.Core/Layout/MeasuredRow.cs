namespace SmartPdf.Core.Layout;

/// <summary>Blocks side by side.</summary>
internal sealed record MeasuredRow : MeasuredBlock
{
    internal required IReadOnlyList<MeasuredBlock> Children { get; init; }

    internal double Gap { get; init; }

    internal StructureTag? Tag { get; init; }

    internal override double Height => Children.Count == 0 ? 0 : Children.Max(static c => c.Height);

    internal override Fragment Place(double x, double y)
    {
        var children = new List<Fragment>(Children.Count);
        var childX = x;
        foreach (var child in Children)
        {
            // A finished column only keeps its place.
            if (child is not MeasuredSpacer { IsPlaceholder: true })
            {
                children.Add(child.Place(childX, y));
            }

            childX += child.Width + Gap;
        }

        return new BoxFragment
        {
            NodePath = Path,
            Kind = Kind,
            Bounds = new LayoutRect { X = x, Y = y, Width = Width, Height = Height },
            BreakReason = Reason,
            Overflow = Overflow,
            Tag = Tag,
            Children = children,
        };
    }

    protected override MeasuredSplit SplitContent(double available, bool force)
    {
        var splits = Children.Select(child => child.Split(available, force)).ToArray();
        if (splits.Any(static s => s.First is null))
        {
            return base.SplitContent(available, force);
        }

        var first = this with { Children = [.. splits.Select(static s => s.First!)] };
        if (splits.All(static s => s.Rest is null))
        {
            return new MeasuredSplit(first, Rest: null);
        }

        MeasuredBlock[] rest = [.. splits.Select((s, i) => s.Rest ?? MeasuredSpacer.Placeholder(Children[i]))];
        return new MeasuredSplit(first, this with { Children = rest, Reason = BreakReason.Continued, BreakBefore = false, Overflow = false });
    }
}
