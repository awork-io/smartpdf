using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>
/// Fills and/or strokes one path. Every SVG shape becomes a path.
/// </summary>
public sealed record SvgPathCommand : SvgCommand
{
    internal SvgPathCommand(string source, NodeList<SvgPathSegment> segments, SvgMatrix transform, SvgFill? fill, SvgStroke? stroke)
        : base(source)
    {
        Segments = segments;
        Transform = transform;
        Fill = fill;
        Stroke = stroke;
    }

    /// <summary>Gets the path, in the coordinates of the element.</summary>
    public NodeList<SvgPathSegment> Segments { get; }

    /// <summary>Gets the transform from element coordinates to the viewport. It applies to the stroke too.</summary>
    public SvgMatrix Transform { get; }

    /// <summary>Gets how to fill the path, or <see langword="null"/> to leave it unfilled.</summary>
    public SvgFill? Fill { get; internal init; }

    /// <summary>Gets how to stroke the path, or <see langword="null"/> for no outline.</summary>
    public SvgStroke? Stroke { get; internal init; }
}
