using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>Colors that change from <see cref="Focus"/> out to the circle around <see cref="Center"/>.</summary>
public sealed record SvgRadialGradient : SvgGradient
{
    internal SvgRadialGradient(
        SvgPoint center,
        double radius,
        SvgPoint focus,
        NodeList<SvgGradientStop> stops,
        SvgSpreadMethod spreadMethod,
        SvgMatrix transform)
        : base(stops, spreadMethod, transform)
    {
        Center = center;
        Radius = radius;
        Focus = focus;
    }

    /// <summary>Gets the center of the circle of offset 1, in gradient coordinates.</summary>
    public SvgPoint Center { get; }

    /// <summary>Gets the radius of the circle of offset 1, above 0.</summary>
    public double Radius { get; }

    /// <summary>Gets the point of offset 0. It lies inside the circle.</summary>
    public SvgPoint Focus { get; }
}
