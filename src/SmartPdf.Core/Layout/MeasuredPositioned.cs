namespace SmartPdf.Core.Layout;

/// <summary>A block at a fixed place in its frame. It is placed at the origin of the frame, not in the flow.</summary>
internal sealed record MeasuredPositioned : MeasuredBlock
{
    internal required MeasuredBlock Child { get; init; }

    /// <summary>Distance of the left edge from that of the frame.</summary>
    internal required double Left { get; init; }

    /// <summary>Distance of the top edge from that of the frame.</summary>
    internal required double Top { get; init; }

    internal required double BoxHeight { get; init; }

    /// <summary>Degrees clockwise around the centre, less than a full turn.</summary>
    internal double Rotation { get; init; }

    internal override double Height => BoxHeight;

    internal override Fragment Place(double x, double y) => new BoxFragment
    {
        NodePath = Path,
        Kind = Kind,
        Bounds = new LayoutRect { X = x + Left, Y = y + Top, Width = Width, Height = BoxHeight },
        Overflow = Overflow,
        Rotation = Rotation,
        Children = [Child.Place(x + Left, y + Top)],
    };
}
