using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Parsing;

/// <summary>The value of <c>fill</c> or <c>stroke</c>.</summary>
/// <param name="Color">The color, or <see langword="null"/> for <c>none</c>.</param>
/// <param name="IsCurrentColor">Whether the element's <c>color</c> property is used instead.</param>
internal readonly record struct SvgPaint(Color? Color, bool IsCurrentColor = false)
{
    internal static SvgPaint None => default;
}
