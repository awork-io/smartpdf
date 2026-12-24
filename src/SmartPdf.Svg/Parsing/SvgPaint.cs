using System.Xml.Linq;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Parsing;

/// <summary>The value of <c>fill</c> or <c>stroke</c>.</summary>
/// <param name="Color">The color, or <see langword="null"/> for <c>none</c>.</param>
/// <param name="IsCurrentColor">Whether the element's <c>color</c> property is used instead.</param>
/// <param name="Gradient">The gradient element of a fill; the color is then only the fallback.</param>
internal readonly record struct SvgPaint(Color? Color, bool IsCurrentColor = false, XElement? Gradient = null)
{
    internal static SvgPaint None => default;
}
