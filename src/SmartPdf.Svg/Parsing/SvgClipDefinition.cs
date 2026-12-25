namespace SmartPdf.Svg.Parsing;

/// <summary>A <c>clipPath</c> as far as it can be read without the element that uses it.</summary>
/// <param name="BoundingBox">Whether its coordinates are fractions of the bounding box of that element.</param>
/// <param name="Transform">The <c>transform</c> of the <c>clipPath</c>.</param>
/// <param name="Shapes">The shapes, each with its own transform only.</param>
internal sealed record SvgClipDefinition(bool BoundingBox, SvgMatrix Transform, IReadOnlyList<SvgClipShape> Shapes);
