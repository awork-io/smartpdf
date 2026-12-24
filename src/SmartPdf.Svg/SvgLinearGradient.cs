using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>Colors that change along the line from <see cref="Start"/> to <see cref="End"/>.</summary>
public sealed record SvgLinearGradient : SvgGradient
{
    internal SvgLinearGradient(
        SvgPoint start,
        SvgPoint end,
        NodeList<SvgGradientStop> stops,
        SvgSpreadMethod spreadMethod,
        SvgMatrix transform)
        : base(stops, spreadMethod, transform)
    {
        Start = start;
        End = end;
    }

    /// <summary>Gets the point of offset 0, in gradient coordinates.</summary>
    public SvgPoint Start { get; }

    /// <summary>Gets the point of offset 1, in gradient coordinates.</summary>
    public SvgPoint End { get; }
}
