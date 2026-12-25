using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>What a <c>clipPath</c> leaves visible: everything inside at least one of its shapes.</summary>
public sealed record SvgClipPath
{
    internal SvgClipPath(NodeList<SvgClipShape> shapes) => Shapes = shapes;

    /// <summary>Gets the shapes; at least one.</summary>
    public NodeList<SvgClipShape> Shapes { get; }
}
