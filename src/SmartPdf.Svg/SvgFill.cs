using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>A solid or gradient fill.</summary>
public sealed record SvgFill
{
    internal SvgFill(Color color, double opacity, SvgFillRule rule)
    {
        Color = color;
        Opacity = opacity;
        Rule = rule;
    }

    /// <summary>
    /// Gets the color. It is opaque; transparency is in <see cref="Opacity"/>. With a <see cref="Gradient"/>, it is
    /// the color of the first stop and is not painted.
    /// </summary>
    public Color Color { get; }

    /// <summary>Gets the opacity, from 0 to 1.</summary>
    public double Opacity { get; internal init; }

    /// <summary>Gets the rule that decides what is inside the path.</summary>
    public SvgFillRule Rule { get; }

    /// <summary>Gets the gradient that fills the path, or <see langword="null"/> for a solid fill.</summary>
    public SvgGradient? Gradient { get; internal init; }
}
