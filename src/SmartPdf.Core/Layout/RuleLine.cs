using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A decorative line of a table or under text, painted as a filled rectangle.</summary>
/// <param name="Bounds">Position and size on the page.</param>
/// <param name="Color">Line color.</param>
internal sealed record RuleLine(LayoutRect Bounds, Color Color);
