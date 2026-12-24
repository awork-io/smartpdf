using SmartPdf.Svg;
using Xunit;
using static SmartPdf.Tests.Svg.SvgSample;

namespace SmartPdf.Tests.Svg;

public sealed class SvgStructureTests
{
    private const string Square = "<rect width=\"10\" height=\"10\"/>";

    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("translate(5 7)", 1, 0, 0, 1, 5, 7)]
    [InlineData("translate(5)", 1, 0, 0, 1, 5, 0)]
    [InlineData("scale(2)", 2, 0, 0, 2, 0, 0)]
    [InlineData("scale(2,3)", 2, 0, 0, 3, 0, 0)]
    [InlineData("rotate(90)", 0, 1, -1, 0, 0, 0)]
    [InlineData("rotate(90 10 10)", 0, 1, -1, 0, 20, 0)]
    [InlineData("skewX(45)", 1, 0, 1, 1, 0, 0)]
    [InlineData("skewY(45)", 1, 1, 0, 1, 0, 0)]
    [InlineData("matrix(1 2 3 4 5 6)", 1, 2, 3, 4, 5, 6)]
    [InlineData("translate(10 0) scale(2), translate(1,1)", 2, 0, 0, 2, 12, 2)]
    public void Transforms_AreComposedLeftToRight(string transform, double a, double b, double c, double d, double e, double f)
    {
        var matrix = Path($"<rect width=\"1\" height=\"1\" transform=\"{transform}\"/>").Transform;

        double[] actual = [matrix.A, matrix.B, matrix.C, matrix.D, matrix.E, matrix.F];
        Assert.Equal([a, b, c, d, e, f], actual.Select(static value => Math.Round(value, 9)));
    }

    [Fact]
    [Spec("SVG-001/R1")]
    public void NestedTransforms_AreFlattenedIntoThePath()
    {
        var path = Path($"<g transform=\"translate(10 20)\"><g transform=\"scale(2)\">{Square}</g></g>");

        Assert.Equal(new SvgPoint(30, 40), path.Transform.Apply(new SvgPoint(10, 10)));
    }

    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("viewBox=\"0 0 40 20\"", 40, 20)]
    [InlineData("width=\"3in\" height=\"144pt\"", 288, 192)]
    [InlineData("width=\"25.4mm\" height=\"1pc\"", 96, 16)]
    [InlineData("width=\"80\" viewBox=\"0 0 40 20\"", 80, 40)]
    [InlineData("width=\"100%\" height=\"100%\" viewBox=\"0 0 40 20\"", 40, 20)]
    public void Size_ComesFromWidthHeightOrViewBox(string attributes, double width, double height)
    {
        var graphic = SvgDocument.Parse(Wrap(Square, attributes));

        Assert.Empty(graphic.Diagnostics);
        Assert.Equal(width, graphic.Width, 6);
        Assert.Equal(height, graphic.Height, 6);
        Assert.Equal(width * 0.75, graphic.WidthInPoints, 6);
    }

    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("", 0, 2, 100, 2)] // Centered horizontally: (400 - 100 × 2) / 2.
    [InlineData("xMinYMin meet", 0, 2, 0, 2)]
    [InlineData("xMaxYMax", 0, 2, 200, 2)]
    [InlineData("xMidYMid slice", -100, 4, 0, 4)]
    [InlineData("none", 0, 4, 0, 2)]
    public void ViewBox_IsFittedAsPreserveAspectRatioSays(string aspect, double y, double scaleX, double x, double scaleY)
    {
        var ratio = aspect.Length == 0 ? string.Empty : $"preserveAspectRatio=\"{aspect}\"";
        var graphic = SvgDocument.Parse(Wrap(Square, $"width=\"400\" height=\"200\" viewBox=\"0 0 100 100\" {ratio}"));

        var matrix = Assert.IsType<SvgPathCommand>(Assert.Single(graphic.Commands)).Transform;
        Assert.Equal((scaleX, scaleY, x, y), (matrix.A, matrix.D, matrix.E, matrix.F));
    }

    [Fact]
    [Spec("SVG-001/R1")]
    public void ViewBoxOrigin_IsSubtracted()
    {
        var graphic = SvgDocument.Parse(Wrap(Square, "viewBox=\"-50 -20 100 100\""));

        var path = Assert.IsType<SvgPathCommand>(Assert.Single(graphic.Commands));
        Assert.Equal(new SvgPoint(50, 20), path.Transform.Apply(new SvgPoint(0, 0)));
    }

    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("href")]
    [InlineData("xlink:href")]
    public void Use_DrawsTheDefinitionWithItsOwnPositionAndStyle(string attribute)
    {
        var graphic = Clean(
            "<defs><g id=\"mark\"><rect id=\"square\" width=\"10\" height=\"10\"/></g></defs>"
            + $"<use {attribute}=\"#mark\" x=\"5\" y=\"6\" fill=\"red\" transform=\"scale(2)\"/>"
            + $"<use {attribute}=\"#square\"/>");

        Assert.Equal(2, graphic.Commands.Count);
        var first = Assert.IsType<SvgPathCommand>(graphic.Commands[0]);
        Assert.Equal(new SvgPoint(10, 12), first.Transform.Apply(default));
        Assert.Equal(255, first.Fill!.Color.R);
        Assert.Equal(0, Assert.IsType<SvgPathCommand>(graphic.Commands[1]).Fill!.Color.R);
    }

    [Fact]
    [Spec("SVG-001/R1")]
    public void GroupOpacity_MakesATransparencyGroup()
    {
        var graphic = Clean($"<g opacity=\"0.5\">{Square}<circle r=\"5\"/></g>");

        var group = Assert.IsType<SvgGroupCommand>(Assert.Single(graphic.Commands));
        Assert.Equal(0.5, group.Opacity);
        Assert.Equal(2, group.Commands.Count);
    }

    [Fact]
    [Spec("SVG-001/R1")]
    public void Opacity_OfASinglePaintNeedsNoGroup_ButFillAndStrokeTogetherDo()
    {
        var single = Path($"<g opacity=\"0.5\"><rect width=\"1\" height=\"1\" fill-opacity=\"0.5\"/></g>");
        var both = Clean("<rect width=\"1\" height=\"1\" stroke=\"red\" opacity=\"0.5\"/>");

        Assert.Equal(0.25, single.Fill!.Opacity);
        var group = Assert.IsType<SvgGroupCommand>(Assert.Single(both.Commands));
        Assert.Equal(1, Assert.IsType<SvgPathCommand>(Assert.Single(group.Commands)).Fill!.Opacity);
    }

    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd\">\n<svg viewBox=\"0 0 1 1\"><rect width=\"1\" height=\"1\"/></svg>")]
    [InlineData("\uFEFF  <?xml version=\"1.0\"?><svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1 1\"><title>t</title><desc>d</desc><metadata/><e:data xmlns:e=\"urn:editor\"/><rect width=\"1\" height=\"1\"/></svg>")]
    public void ExportedFiles_WithDoctypeNamespaceAndEditorData_AreRead(string markup)
    {
        Assert.True(SvgDocument.TryParse(markup, out var graphic));

        Assert.Empty(graphic.Diagnostics);
        Assert.Single(graphic.Commands);
    }
}
