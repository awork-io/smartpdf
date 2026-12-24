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
}
