using SmartPdf.Core.Imaging;

namespace SmartPdf.Core.Layout;

/// <summary>An image with its final size.</summary>
internal sealed record MeasuredImage : MeasuredBlock
{
    internal required RasterImage Image { get; init; }

    internal required double ImageHeight { get; init; }

    internal string? AlternateText { get; init; }

    internal override double Height => ImageHeight;

    internal override Fragment Place(double x, double y) => new ImageFragment
    {
        NodePath = Path,
        Kind = Kind,
        Bounds = new LayoutRect { X = x, Y = y, Width = Width, Height = ImageHeight },
        BreakReason = Reason,
        Overflow = Overflow,
        Image = Image,
        AlternateText = AlternateText,
    };
}
