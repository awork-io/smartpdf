using SmartPdf.Core.Model;
using SmartPdf.Svg.Parsing;

namespace SmartPdf.Svg;

/// <summary>
/// A gradient as it applies to one path: an <see cref="SvgLinearGradient"/> or an <see cref="SvgRadialGradient"/>.
/// </summary>
public abstract record SvgGradient
{
    private protected SvgGradient(NodeList<SvgGradientStop> stops, SvgSpreadMethod spreadMethod, SvgMatrix transform)
    {
        Stops = stops;
        SpreadMethod = spreadMethod;
        Transform = transform;
    }

    /// <summary>Gets the colors, at least two, in ascending order of their offsets.</summary>
    public NodeList<SvgGradientStop> Stops { get; }

    /// <summary>Gets what is painted beyond the end stops.</summary>
    public SvgSpreadMethod SpreadMethod { get; }

    /// <summary>
    /// Gets the transform from gradient coordinates to element coordinates. It holds <c>gradientTransform</c> and,
    /// for <c>objectBoundingBox</c> units, the bounding box of the path.
    /// </summary>
    public SvgMatrix Transform { get; }

    // The part of the plane the path covers, in gradient coordinates.
    internal SvgBounds Area { get; init; }

    // The gradient runs from the first period to the last one; 0 and 1 for pad.
    internal int FirstPeriod { get; init; }

    internal int LastPeriod { get; init; } = 1;
}
