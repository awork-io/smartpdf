using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>A solid fill.</summary>
public sealed record SvgFill
{
    internal SvgFill(Color color, double opacity, SvgFillRule rule)
    {
        Color = color;
        Opacity = opacity;
        Rule = rule;
    }

    /// <summary>Gets the color. It is opaque; transparency is in <see cref="Opacity"/>.</summary>
    public Color Color { get; }

    /// <summary>Gets the opacity, from 0 to 1.</summary>
    public double Opacity { get; internal init; }

    /// <summary>Gets the rule that decides what is inside the path.</summary>
    public SvgFillRule Rule { get; }
}
