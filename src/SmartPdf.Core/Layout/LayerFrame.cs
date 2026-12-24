namespace SmartPdf.Core.Layout;

/// <summary>The area of one layer, a page or the bounds of a stack, and the blocks that are placed in it.</summary>
internal sealed class LayerFrame(double width, double height)
{
    internal double Width { get; } = width;

    internal double Height { get; } = height;

    /// <summary>The positioned blocks of the layer, in paint order.</summary>
    internal List<MeasuredPositioned> Positioned { get; } = [];
}
