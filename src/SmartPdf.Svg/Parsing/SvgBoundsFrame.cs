namespace SmartPdf.Svg.Parsing;

/// <summary>
/// Measures the geometry bounding box of one element while it is read, for an <c>objectBoundingBox</c> clip path.
/// </summary>
/// <param name="toElement">The transform from the viewport to the coordinates of the element.</param>
internal sealed class SvgBoundsFrame(SvgMatrix toElement)
{
    internal SvgBounds Bounds { get; private set; } = SvgBounds.Empty;

    /// <summary>Text has no size before a font is chosen, so its box cannot be known here.</summary>
    internal bool HasText { get; set; }

    internal void Add(IReadOnlyList<SvgPathSegment> segments, SvgMatrix transform) =>
        Bounds = Bounds.Union(SvgBounds.Of(segments, toElement.Multiply(transform)));
}
