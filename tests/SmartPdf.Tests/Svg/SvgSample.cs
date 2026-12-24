using System.Globalization;
using SmartPdf.Svg;
using Xunit;

namespace SmartPdf.Tests.Svg;

/// <summary>Small helpers for SVG tests.</summary>
internal static class SvgSample
{
    internal static string Wrap(string body, string attributes = "viewBox=\"0 0 100 100\"") =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" {attributes}>{body}</svg>";

    /// <summary>Parses markup that must be read without any diagnostic.</summary>
    internal static SvgGraphic Clean(string body)
    {
        var graphic = SvgDocument.Parse(Wrap(body));
        Assert.Empty(graphic.Diagnostics);
        return graphic;
    }

    /// <summary>Parses a body that paints exactly one path.</summary>
    internal static SvgPathCommand Path(string body) => Assert.IsType<SvgPathCommand>(Assert.Single(Clean(body).Commands));

    /// <summary>Writes segments compactly, such as <c>M 1 2 L 3 4 Z</c>.</summary>
    internal static string Describe(SvgPathCommand command) => string.Join(' ', command.Segments.Select(static segment => segment.Verb switch
    {
        SvgPathVerb.MoveTo => $"M {Point(segment.End)}",
        SvgPathVerb.LineTo => $"L {Point(segment.End)}",
        SvgPathVerb.CubicTo => $"C {Point(segment.Control1)} {Point(segment.Control2)} {Point(segment.End)}",
        _ => "Z",
    }));

    internal static string Point(SvgPoint point) => $"{Number(point.X)} {Number(point.Y)}";

    private static string Number(double value)
    {
        var rounded = Math.Round(value, 2);
        return (rounded == 0 ? 0 : rounded).ToString(CultureInfo.InvariantCulture);
    }
}
