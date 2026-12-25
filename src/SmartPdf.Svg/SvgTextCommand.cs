using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>
/// One <c>text</c> element. It is painted as real, searchable PDF text in a font that the writer is given.
/// </summary>
public sealed record SvgTextCommand : SvgCommand
{
    internal SvgTextCommand(string source, NodeList<SvgTextSpan> spans, SvgMatrix transform)
        : base(source)
    {
        Spans = spans;
        Transform = transform;
    }

    /// <summary>Gets the pieces of the text, in document order.</summary>
    public NodeList<SvgTextSpan> Spans { get; }

    /// <summary>Gets the transform from element coordinates to the viewport.</summary>
    public SvgMatrix Transform { get; }
}
