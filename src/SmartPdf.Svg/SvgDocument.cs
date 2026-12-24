using SmartPdf.Core.Diagnostics;
using SmartPdf.Svg.Parsing;

namespace SmartPdf.Svg;

/// <summary>
/// Reads SVG markup into an <see cref="SvgGraphic"/>. External files, URLs and DTDs are never loaded.
/// </summary>
public static class SvgDocument
{
    /// <summary>
    /// Parses SVG markup. It does not throw for bad markup or unsupported features; see
    /// <see cref="SvgGraphic.Diagnostics"/>.
    /// </summary>
    /// <param name="svg">The markup of one SVG document.</param>
    /// <returns>The display list. It is empty when the markup cannot be read at all.</returns>
    public static SvgGraphic Parse(string svg)
    {
        ArgumentNullException.ThrowIfNull(svg);
        return SvgParser.Parse(svg);
    }

    /// <summary>Parses SVG markup and reports whether it could be used.</summary>
    /// <param name="svg">The markup of one SVG document.</param>
    /// <param name="graphic">The display list, also on failure, with its diagnostics.</param>
    /// <returns>
    /// <see langword="false"/> when there is an <see cref="DiagnosticSeverity.Error"/> diagnostic. Warnings, such as
    /// a dropped filter, do not fail.
    /// </returns>
    public static bool TryParse(string? svg, out SvgGraphic graphic)
    {
        graphic = SvgParser.Parse(svg ?? string.Empty);
        return !graphic.Diagnostics.Any(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }
}
