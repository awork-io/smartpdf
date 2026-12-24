using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Parsing;

/// <summary>
/// A gradient element with what it inherits through <c>href</c>, before it is applied to a path.
/// </summary>
/// <param name="IsRadial">Whether it is a <c>radialGradient</c>.</param>
/// <param name="UserSpace">Whether <c>gradientUnits</c> is <c>userSpaceOnUse</c>.</param>
/// <param name="From">Linear: <c>x1, y1</c>. Radial: the focus.</param>
/// <param name="To">Linear: <c>x2, y2</c>. Radial: the center.</param>
/// <param name="Radius">The radius of a radial gradient.</param>
/// <param name="Transform">The <c>gradientTransform</c>.</param>
/// <param name="Spread">The <c>spreadMethod</c>.</param>
/// <param name="Stops">The stops.</param>
internal sealed record SvgGradientDefinition(
    bool IsRadial,
    bool UserSpace,
    SvgPoint From,
    SvgPoint To,
    double Radius,
    SvgMatrix Transform,
    SvgSpreadMethod Spread,
    NodeList<SvgGradientStop> Stops);
