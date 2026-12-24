using SmartPdf.Core.Model;
using SmartPdf.Svg;
using Xunit;
using static SmartPdf.Tests.Svg.SvgSample;

namespace SmartPdf.Tests.Svg;

public sealed class SvgShapeTests
{
    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("<rect x=\"1\" y=\"2\" width=\"10\" height=\"20\"/>", "M 1 2 L 11 2 L 11 22 L 1 22 Z")]
    [InlineData("<rect width=\"50%\" height=\"100%\"/>", "M 0 0 L 50 0 L 50 100 L 0 100 Z")]
    [InlineData("<line x1=\"1\" y1=\"2\" x2=\"3\" y2=\"4\" stroke=\"black\"/>", "M 1 2 L 3 4")]
    [InlineData("<polyline points=\"0,0 10,0 10,10\"/>", "M 0 0 L 10 0 L 10 10")]
    [InlineData("<polygon points=\"0 0 10 0 10 10\"/>", "M 0 0 L 10 0 L 10 10 Z")]
    public void BasicShapes_BecomePaths(string body, string expected) => Assert.Equal(expected, Describe(Path(body)));

    [Fact]
    [Spec("SVG-001/R1")]
    public void RoundedRectangle_HasFourCornerCurves()
    {
        // ry follows rx when it is missing, and both are limited to half the side.
        var path = Path("<rect width=\"40\" height=\"10\" rx=\"8\"/>");

        Assert.Equal(4, path.Segments.Count(static segment => segment.Verb == SvgPathVerb.CubicTo));
        Assert.Equal(new SvgPoint(8, 0), path.Segments[0].End);
        Assert.Equal(new SvgPoint(40, 5), path.Segments[2].End);
    }

    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("<circle cx=\"50\" cy=\"40\" r=\"10\"/>", 10, 10)]
    [InlineData("<ellipse cx=\"50\" cy=\"40\" rx=\"20\" ry=\"5\"/>", 20, 5)]
    public void CirclesAndEllipses_AreFourCurves(string body, double rx, double ry)
    {
        var path = Path(body);

        Assert.Equal(
            [new SvgPoint(50 + rx, 40), new SvgPoint(50, 40 + ry), new SvgPoint(50 - rx, 40), new SvgPoint(50, 40 - ry), new SvgPoint(50 + rx, 40)],
            path.Segments.Where(static segment => segment.Verb != SvgPathVerb.Close)
                .Select(static segment => new SvgPoint(Math.Round(segment.End.X, 6), Math.Round(segment.End.Y, 6))));
    }

    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("<rect width=\"0\" height=\"10\"/>")]
    [InlineData("<circle r=\"0\"/>")]
    [InlineData("<path d=\"\"/>")]
    [InlineData("<path d=\"M1 1\"/>")]
    [InlineData("<line x2=\"10\"/>")] // No stroke, and a line has no inside.
    [InlineData("<rect width=\"5\" height=\"5\" fill=\"none\"/>")]
    [InlineData("<rect width=\"5\" height=\"5\" transform=\"scale(0)\"/>")]
    public void ShapesThatPaintNothing_AreLeftOut(string body) => Assert.Empty(Clean(body).Commands);

    [Fact]
    [Spec("SVG-001/R1")]
    public void PresentationAttributes_SetFillAndStroke()
    {
        var path = Path(
            "<rect width=\"10\" height=\"10\" fill=\"#3366cc\" fill-rule=\"evenodd\" fill-opacity=\"0.5\" stroke=\"rgb(255, 0, 0)\" "
            + "stroke-width=\"3\" stroke-linecap=\"round\" stroke-linejoin=\"bevel\" stroke-miterlimit=\"2\" "
            + "stroke-dasharray=\"4, 2\" stroke-dashoffset=\"-1\" stroke-opacity=\"25%\"/>");

        Assert.Equal((Color.Rgb(0x33, 0x66, 0xCC), 0.5, SvgFillRule.EvenOdd), (path.Fill!.Color, path.Fill.Opacity, path.Fill.Rule));
        var stroke = path.Stroke!;
        Assert.Equal((Color.Rgb(255, 0, 0), 0.25, 3.0), (stroke.Color, stroke.Opacity, stroke.Width));
        Assert.Equal((SvgLineCap.Round, SvgLineJoin.Bevel, 2.0), (stroke.LineCap, stroke.LineJoin, stroke.MiterLimit));
        Assert.Equal([4.0, 2.0], stroke.DashArray);
        Assert.Equal(5, stroke.DashOffset);
    }

    [Fact]
    [Spec("SVG-001/R1")]
    public void Defaults_AreBlackNonzeroFillWithoutStroke()
    {
        var path = Path("<rect width=\"10\" height=\"10\"/>");

        Assert.Equal((Color.Black, 1.0, SvgFillRule.NonZero), (path.Fill!.Color, path.Fill.Opacity, path.Fill.Rule));
        Assert.Null(path.Stroke);
    }

    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("#f00", 255, 0, 0)]
    [InlineData("#00FF00", 0, 255, 0)]
    [InlineData("RebeccaPurple", 102, 51, 153)]
    [InlineData("rgb(0%, 50%, 100%)", 0, 128, 255)]
    [InlineData("rgb(1 2 3)", 1, 2, 3)]
    [InlineData("url(#missing) blue", 0, 0, 255)]
    public void Colors_InAllCommonForms(string fill, byte red, byte green, byte blue)
    {
        var graphic = SvgDocument.Parse(Wrap($"<rect width=\"1\" height=\"1\" fill=\"{fill}\"/>"));

        var path = Assert.IsType<SvgPathCommand>(Assert.Single(graphic.Commands));
        Assert.Equal(Color.Rgb(red, green, blue), path.Fill!.Color);
    }

    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("rgba(255,0,0,0.5)")]
    [InlineData("#ff000080")]
    public void ColorAlpha_BecomesOpacity(string fill)
    {
        var path = Path($"<rect width=\"1\" height=\"1\" fill=\"{fill}\" fill-opacity=\"0.5\"/>");

        Assert.Equal(Color.Rgb(255, 0, 0), path.Fill!.Color);
        Assert.Equal(0.25, path.Fill.Opacity, 2);
    }

    [Fact]
    [Spec("SVG-001/R1")]
    public void Styles_AreInheritedAndTheStyleAttributeWins()
    {
        var path = Path(
            "<g fill=\"red\" color=\"lime\" stroke-width=\"5\">"
            + "<rect width=\"1\" height=\"1\" fill=\"blue\" stroke=\"currentColor\" style=\"fill: currentColor !important\"/></g>");

        Assert.Equal(Color.Rgb(0, 255, 0), path.Fill!.Color);
        Assert.Equal((Color.Rgb(0, 255, 0), 5.0), (path.Stroke!.Color, path.Stroke.Width));
    }

    [Fact]
    [Spec("SVG-001/R1")]
    public void HiddenElements_AreNotPainted()
    {
        var graphic = Clean(
            "<g display=\"none\"><rect width=\"1\" height=\"1\"/></g>"
            + "<g visibility=\"hidden\"><rect width=\"2\" height=\"2\"/><rect width=\"3\" height=\"3\" visibility=\"visible\"/></g>");

        Assert.Equal("/svg/g[2]/rect[2]", Assert.Single(graphic.Commands).Source);
    }
}
