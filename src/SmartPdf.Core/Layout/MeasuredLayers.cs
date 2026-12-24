namespace SmartPdf.Core.Layout;

/// <summary>Blocks on top of each other. The primary one gives the size; it is never cut.</summary>
internal sealed record MeasuredLayers : MeasuredBlock
{
    /// <summary><see langword="null"/> if the primary node takes no space.</summary>
    internal required MeasuredBlock? Primary { get; init; }

    /// <summary>The margin of <see cref="Primary"/>. The layers lie inside it.</summary>
    internal Spacing Margin { get; init; }

    internal required IReadOnlyList<MeasuredBlock> Background { get; init; }

    internal required IReadOnlyList<MeasuredBlock> Foreground { get; init; }

    internal override double Height => Primary?.Height ?? 0;

    internal override bool BreaksBefore => BreakBefore || Primary?.BreaksBefore == true;

    internal override bool BreaksAfter => Primary?.BreaksAfter == true;

    internal override Fragment Place(double x, double y)
    {
        var (left, top) = (x + Margin.Left, y + Margin.Top);
        return new BoxFragment
        {
            NodePath = Path,
            Kind = Kind,
            Bounds = new LayoutRect { X = left, Y = top, Width = Width - Margin.Horizontal, Height = Height - Margin.Vertical },
            BreakReason = Reason,
            Overflow = Overflow,
            Children =
            [
                .. Background.Select(layer => layer.Place(left, top)),
                .. Primary is null ? [] : new[] { Primary.Place(x, y) },
                .. Foreground.Select(layer => layer.Place(left, top)),
            ],
        };
    }
}
