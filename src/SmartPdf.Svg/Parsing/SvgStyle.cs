using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Parsing;

/// <summary>
/// The inherited presentation properties in effect for an element, with their initial values.
/// </summary>
internal sealed record SvgStyle
{
    internal SvgPaint Fill { get; init; } = new(Core.Model.Color.Black);

    internal SvgPaint Stroke { get; init; } = SvgPaint.None;

    internal Color Color { get; init; } = Core.Model.Color.Black;

    internal double FillOpacity { get; init; } = 1;

    internal double StrokeOpacity { get; init; } = 1;

    internal double StrokeWidth { get; init; } = 1;

    internal SvgLineCap LineCap { get; init; }

    internal SvgLineJoin LineJoin { get; init; }

    internal double MiterLimit { get; init; } = 4;

    internal NodeList<double> DashArray { get; init; } = [];

    internal double DashOffset { get; init; }

    internal SvgFillRule FillRule { get; init; }

    internal bool Visible { get; init; } = true;

    internal double FontSize { get; init; } = 16;

    internal bool Bold { get; init; }

    internal bool Italic { get; init; }

    internal SvgTextAnchor Anchor { get; init; }

    /// <summary>The <c>font-family</c> in effect; it is reported, because text takes the document's font.</summary>
    internal string? FontFamily { get; init; }

    /// <summary>The text properties in effect that are not supported.</summary>
    internal NodeList<string> TextEffects { get; init; } = [];
}
