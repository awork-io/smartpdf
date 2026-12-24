using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A horizontal rule.</summary>
internal sealed record MeasuredDivider : MeasuredBlock
{
    internal required double Thickness { get; init; }

    internal required Color Color { get; init; }

    internal override double Height => Thickness;

    internal override Fragment Place(double x, double y) => new DividerFragment
    {
        NodePath = Path,
        Kind = Kind,
        Bounds = new LayoutRect { X = x, Y = y, Width = Width, Height = Thickness },
        BreakReason = Reason,
        Overflow = Overflow,
        Color = Color,
    };
}
