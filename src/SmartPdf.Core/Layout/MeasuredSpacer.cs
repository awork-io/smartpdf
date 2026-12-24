namespace SmartPdf.Core.Layout;

/// <summary>White space.</summary>
internal sealed record MeasuredSpacer : MeasuredBlock
{
    internal required double Size { get; init; }

    internal bool IsPlaceholder { get; init; }

    internal override double Height => Size;

    /// <summary>Holds the place of a row column that has nothing left to paint.</summary>
    internal static MeasuredSpacer Placeholder(MeasuredBlock column) =>
        new() { Path = column.Path, Kind = column.Kind, Width = column.Width, Size = 0, IsPlaceholder = true };

    internal override Fragment Place(double x, double y) => new BoxFragment
    {
        NodePath = Path,
        Kind = Kind,
        Bounds = new LayoutRect { X = x, Y = y, Width = Width, Height = Size },
        BreakReason = Reason,
        Overflow = Overflow,
    };
}
