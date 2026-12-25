using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>One shape of a clip path.</summary>
public sealed record SvgClipShape
{
    internal SvgClipShape(NodeList<SvgPathSegment> segments, SvgMatrix transform, SvgFillRule rule)
    {
        Segments = segments;
        Transform = transform;
        Rule = rule;
    }

    /// <summary>Gets the outline, in its own coordinates.</summary>
    public NodeList<SvgPathSegment> Segments { get; }

    /// <summary>Gets the transform from those coordinates to the viewport.</summary>
    public SvgMatrix Transform { get; }

    /// <summary>Gets the <c>clip-rule</c>: what is inside the outline.</summary>
    public SvgFillRule Rule { get; }
}
