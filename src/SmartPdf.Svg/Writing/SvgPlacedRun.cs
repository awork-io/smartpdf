using SmartPdf.Core.Text;

namespace SmartPdf.Svg.Writing;

/// <summary>Shaped text with the place of its baseline origin, in element coordinates.</summary>
/// <param name="Run">The glyphs.</param>
/// <param name="X">Where the run starts.</param>
/// <param name="Y">The baseline; y points down.</param>
/// <param name="FontSize">The font size.</param>
/// <param name="Fill">The paint.</param>
internal sealed record SvgPlacedRun(GlyphRun Run, double X, double Y, double FontSize, SvgFill Fill);
