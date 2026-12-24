using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>A solid outline.</summary>
public sealed record SvgStroke
{
    internal SvgStroke(
        Color color,
        double opacity,
        double width,
        SvgLineCap lineCap,
        SvgLineJoin lineJoin,
        double miterLimit,
        NodeList<double> dashArray,
        double dashOffset)
    {
        Color = color;
        Opacity = opacity;
        Width = width;
        LineCap = lineCap;
        LineJoin = lineJoin;
        MiterLimit = miterLimit;
        DashArray = dashArray;
        DashOffset = dashOffset;
    }

    /// <summary>Gets the color. It is opaque; transparency is in <see cref="Opacity"/>.</summary>
    public Color Color { get; }

    /// <summary>Gets the opacity, from 0 to 1.</summary>
    public double Opacity { get; internal init; }

    /// <summary>Gets the line width, above 0, in element coordinates.</summary>
    public double Width { get; }

    /// <summary>Gets the shape of line ends.</summary>
    public SvgLineCap LineCap { get; }

    /// <summary>Gets the shape of corners.</summary>
    public SvgLineJoin LineJoin { get; }

    /// <summary>Gets how far a mitered corner may reach, as a ratio to the line width; at least 1.</summary>
    public double MiterLimit { get; }

    /// <summary>Gets alternating dash and gap lengths; empty for a solid line.</summary>
    public NodeList<double> DashArray { get; }

    /// <summary>Gets the distance into the dash pattern at which the line starts.</summary>
    public double DashOffset { get; }
}
