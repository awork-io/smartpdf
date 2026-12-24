using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>One color of a gradient and where it is.</summary>
public readonly record struct SvgGradientStop
{
    internal SvgGradientStop(double offset, Color color, double opacity)
    {
        Offset = offset;
        Color = color;
        Opacity = opacity;
    }

    /// <summary>Gets the position, from 0 to 1 and never below the one of the stop before.</summary>
    public double Offset { get; }

    /// <summary>Gets the color. It is opaque; transparency is in <see cref="Opacity"/>.</summary>
    public Color Color { get; }

    /// <summary>Gets the opacity, from 0 to 1.</summary>
    public double Opacity { get; }
}
