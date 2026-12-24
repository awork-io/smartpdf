using SmartPdf.Core.Model;
using SmartPdf.Svg;
using Xunit;
using static SmartPdf.Tests.Svg.SvgSample;

namespace SmartPdf.Tests.Svg;

public sealed class SvgGradientTests
{
    private const string Stops = "<stop offset=\"0\" stop-color=\"red\"/><stop offset=\"1\" stop-color=\"blue\"/>";

    private const string Rect = "<rect x=\"10\" y=\"20\" width=\"40\" height=\"30\" fill=\"url(#g)\"/>";

    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    [Fact]
    [Spec("SVG-001/R5")]
    public void LinearGradient_DefaultsToTheBoundingBox()
    {
        var gradient = Linear($"<defs><linearGradient id=\"g\">{Stops}</linearGradient></defs>{Rect}");

        Assert.Equal((new SvgPoint(0, 0), new SvgPoint(1, 0)), (gradient.Start, gradient.End));
        Assert.Equal(new SvgMatrix(40, 0, 0, 30, 10, 20), gradient.Transform);
        Assert.Equal(SvgSpreadMethod.Pad, gradient.SpreadMethod);
        Assert.Equal([(0, Red, 1), (1, Blue, 1)], gradient.Stops.Select(static s => (s.Offset, s.Color, s.Opacity)));
    }

    [Fact]
    [Spec("SVG-001/R5")]
    public void RadialGradient_DefaultsToTheCenterOfTheBoundingBox()
    {
        var gradient = Radial($"<radialGradient id=\"g\">{Stops}</radialGradient>{Rect}");

        Assert.Equal((new SvgPoint(0.5, 0.5), 0.5, new SvgPoint(0.5, 0.5)), (gradient.Center, gradient.Radius, gradient.Focus));
        Assert.Equal(new SvgMatrix(40, 0, 0, 30, 10, 20), gradient.Transform);
    }

    [Fact]
    [Spec("SVG-001/R5")]
    public void UserSpace_ReadsUnitsPercentagesAndTheGradientTransform()
    {
        var gradient = Linear(
            "<linearGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" x1=\"10\" y1=\"25%\" x2=\"50%\" y2=\"1in\" "
            + $"gradientTransform=\"translate(2 3)\" spreadMethod=\"reflect\">{Stops}</linearGradient>{Rect}");

        Assert.Equal((new SvgPoint(10, 25), new SvgPoint(50, 96)), (gradient.Start, gradient.End));
        Assert.Equal(new SvgMatrix(1, 0, 0, 1, 2, 3), gradient.Transform);
        Assert.Equal(SvgSpreadMethod.Reflect, gradient.SpreadMethod);
    }

    [Fact]
    [Spec("SVG-001/R5")]
    public void GradientTransform_AppliesInsideTheBoundingBox()
    {
        var gradient = Linear($"<linearGradient id=\"g\" gradientTransform=\"scale(0.5)\">{Stops}</linearGradient>{Rect}");

        Assert.Equal(new SvgMatrix(20, 0, 0, 15, 10, 20), gradient.Transform);
    }

    [Theory]
    [Spec("SVG-001/R5")]
    [InlineData("M0 0 C0 100 100 100 100 0 Z", 100, 75)]
    [InlineData("M0 50 Q50 -50 100 50 Z", 100, 50)]
    [InlineData("M0 0 H40 V30 Z M500 500", 40, 30)]
    public void BoundingBox_IsThatOfTheCurveNotOfItsControlPoints(string data, double width, double height)
    {
        var gradient = Linear($"<linearGradient id=\"g\">{Stops}</linearGradient><path d=\"{data}\" fill=\"url(#g)\"/>");

        Assert.Equal((width, height), (Math.Round(gradient.Transform.A, 6), Math.Round(gradient.Transform.D, 6)));
    }

    [Fact]
    [Spec("SVG-001/R5")]
    public void Href_InheritsAttributesAndStops()
    {
        var gradient = Radial(
            $"<linearGradient id=\"colors\" spreadMethod=\"repeat\">{Stops}</linearGradient>"
            + "<radialGradient id=\"shape\" xlink:href=\"#colors\" r=\"0.75\" cx=\"0.25\"/>"
            + $"<radialGradient id=\"g\" href=\"#shape\" cx=\"1\"/>{Rect}");

        Assert.Equal((new SvgPoint(1, 0.5), 0.75), (gradient.Center, gradient.Radius));
        Assert.Equal(SvgSpreadMethod.Repeat, gradient.SpreadMethod);
        Assert.Equal([Red, Blue], gradient.Stops.Select(static s => s.Color));
    }

    [Fact]
    [Spec("SVG-001/R5")]
    public void Stops_ReadStylesOpacityAndColorsAndNeverGoBack()
    {
        var gradient = Linear(
            "<g color=\"lime\"><linearGradient id=\"g\">"
            + "<stop offset=\"60%\" style=\"stop-color: red; stop-opacity: 50%\"/>"
            + "<stop offset=\"0.2\" stop-color=\"rgba(0, 0, 255, 0.5)\" stop-opacity=\"0.5\"/>"
            + "<stop offset=\"7\" stop-color=\"currentColor\"/>"
            + $"<stop/></linearGradient></g>{Rect}");

        Assert.Equal(
            [(0.6, Red, 0.5), (0.6, Blue, 0.25), (1, Color.Rgb(0, 255, 0), 1), (1, Color.Black, 1)],
            gradient.Stops.Select(static s => (s.Offset, s.Color, Math.Round(s.Opacity, 2))));
    }

    [Fact]
    [Spec("SVG-001/R5")]
    public void FocusOutsideTheCircle_IsMovedInside()
    {
        var gradient = Radial($"<radialGradient id=\"g\" cx=\"0.5\" cy=\"0.5\" r=\"0.5\" fx=\"2\">{Stops}</radialGradient>{Rect}");

        Assert.Equal(new SvgPoint(0.9995, 0.5), gradient.Focus);
    }

    [Theory]
    [Spec("SVG-001/R5")]
    [InlineData("<linearGradient id=\"g\"><stop stop-color=\"blue\" stop-opacity=\"0.5\"/></linearGradient>")]
    [InlineData("<linearGradient id=\"g\" x2=\"0\"><stop stop-color=\"red\"/><stop stop-color=\"blue\" stop-opacity=\"0.5\"/></linearGradient>")]
    [InlineData("<radialGradient id=\"g\" r=\"0\"><stop stop-color=\"red\"/><stop stop-color=\"blue\" stop-opacity=\"0.5\"/></radialGradient>")]
    public void OneStopOrNoLength_IsTheSolidLastColor(string definition)
    {
        var fill = Path(definition + Rect).Fill!;

        Assert.Equal((Blue, 0.5, null), (fill.Color, fill.Opacity, fill.Gradient));
    }

    [Theory]
    [Spec("SVG-001/R5")]
    [InlineData("<linearGradient id=\"g\"/>")]
    [InlineData("<linearGradient id=\"g\"><stop stop-opacity=\"0\"/></linearGradient>")]
    public void GradientWithNothingToPaint_LeavesTheShapeUnfilled(string definition) =>
        Assert.Empty(Clean(definition + Rect).Commands);

    [Fact]
    [Spec("SVG-001/R5")]
    public void EmptyBoundingBox_UsesTheFallbackPaint()
    {
        const string Definition = "<linearGradient id=\"g\"><stop stop-color=\"red\"/><stop offset=\"1\"/></linearGradient>";

        var path = Path(Definition + "<path d=\"M0 5 H10\" fill=\"url(#g) lime\" stroke=\"black\"/>");
        var bare = Path(Definition + "<path d=\"M0 5 H10\" fill=\"url('#g')\" stroke=\"black\"/>");

        Assert.Equal((Color.Rgb(0, 255, 0), null), (path.Fill!.Color, path.Fill.Gradient));
        Assert.Null(bare.Fill);
    }

    [Fact]
    [Spec("SVG-001/R5")]
    public void OpacityOfTheShape_IsKeptNextToTheGradient()
    {
        var fill = Path($"<linearGradient id=\"g\">{Stops}</linearGradient>"
            + "<g fill=\"url(#g)\" fill-opacity=\"0.5\"><rect width=\"1\" height=\"1\" opacity=\"0.5\"/></g>").Fill!;

        Assert.Equal(0.25, fill.Opacity);
        Assert.NotNull(fill.Gradient);
    }

    [Theory]
    [Spec("SVG-001/R2")]
    [InlineData("<linearGradient id=\"g\" x1=\"left\">", "SPDF-SVG-012", "/svg/linearGradient[1]")]
    [InlineData("<linearGradient id=\"g\" gradientUnits=\"page\">", "SPDF-SVG-012", "/svg/linearGradient[1]")]
    [InlineData("<linearGradient id=\"g\" spreadMethod=\"mirror\">", "SPDF-SVG-012", "/svg/linearGradient[1]")]
    [InlineData("<linearGradient id=\"g\" gradientTransform=\"turn(1)\">", "SPDF-SVG-012", "/svg/linearGradient[1]")]
    [InlineData("<linearGradient id=\"g\" href=\"#g\">", "SPDF-SVG-014", "/svg/linearGradient[1]")]
    [InlineData("<linearGradient id=\"g\" href=\"other.svg#a\">", "SPDF-SVG-014", "/svg/linearGradient[1]")]
    [InlineData("<linearGradient id=\"g\"><stop offset=\"x\"/>", "SPDF-SVG-012", "/svg/linearGradient[1]/stop[1]")]
    [InlineData("<radialGradient id=\"g\" r=\"-1\">", "SPDF-SVG-012", "/svg/radialGradient[1]")]
    [InlineData("<radialGradient id=\"g\" fr=\"0.2\">", "SPDF-SVG-011", "/svg/radialGradient[1]")]
    [InlineData("<linearGradient id=\"g\" x2=\"0.001\" spreadMethod=\"repeat\">", "SPDF-SVG-012", "/svg/linearGradient[1]")]
    public void ProblemsInGradients_AreReportedOnce(string start, string code, string path)
    {
        var name = start[1..start.IndexOf(' ')];

        var graphic = SvgDocument.Parse(Wrap($"{start}{Stops}</{name}>{Rect}{Rect.Replace("x=\"10\"", "x=\"11\"", StringComparison.Ordinal)}"));

        var diagnostic = Assert.Single(graphic.Diagnostics);
        Assert.Equal((code, path), (diagnostic.Code, diagnostic.Path));
    }

    [Theory]
    [Spec("SVG-001/R2")]
    [InlineData("stroke=\"url(#g)\"")]
    [InlineData("fill=\"url(#tile)\" stroke=\"black\"")]
    [InlineData("fill=\"url(#none) url(#g)\" stroke=\"black\"")]
    public void GradientStrokesPatternsAndBrokenReferences_AreListed(string attributes)
    {
        var graphic = SvgDocument.Parse(Wrap(
            $"<linearGradient id=\"g\">{Stops}</linearGradient><rect id=\"tile\" width=\"0\"/><rect width=\"1\" height=\"1\" {attributes}/>"));

        Assert.Equal("SPDF-SVG-011", Assert.Single(graphic.Diagnostics).Code);
        Assert.Null(Assert.IsType<SvgPathCommand>(Assert.Single(graphic.Commands)).Fill?.Gradient);
    }

    [Fact]
    [Spec("SVG-001/R6")]
    public void LinearGradient_IsAnAxialShadingClippedToThePath()
    {
        var (objects, contents) = SvgPdfWriterTests.Write(Wrap($"<linearGradient id=\"g\">{Stops}</linearGradient>{Rect}"));

        Assert.Equal(
            "q\nq\n10 20 m\n50 20 l\n50 50 l\n10 50 l\nh\nW n\n40 0 0 30 10 20 cm\n/Sh1 sh\nQ\nQ\n",
            Assert.Single(contents));
        Assert.Contains("/Shading << /Sh1 << /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 1 0] /Domain [0 1]", objects, StringComparison.Ordinal);
        Assert.Contains("/FunctionType 2 /Domain [0 1] /C0 [1 0 0] /C1 [0 0 1] /N 1", objects, StringComparison.Ordinal);
        Assert.Contains("/Extend [true true]", objects, StringComparison.Ordinal);
        Assert.DoesNotContain("/FunctionType 3", objects, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R6")]
    public void SeveralStops_AreStitchedAndEqualOffsetsMakeAHardEdge()
    {
        var (objects, _) = SvgPdfWriterTests.Write(Wrap(
            "<linearGradient id=\"g\"><stop offset=\"0.25\" stop-color=\"red\"/><stop offset=\"0.5\" stop-color=\"lime\"/>"
            + $"<stop offset=\"0.5\" stop-color=\"blue\"/><stop offset=\"0.75\"/></linearGradient>{Rect}"));

        Assert.Contains("/FunctionType 3 /Domain [0 1] /Functions [", objects, StringComparison.Ordinal);
        Assert.Contains("/Bounds [0.25 0.5 0.75] /Encode [0 1 0 1 0 1 0 1]", objects, StringComparison.Ordinal);
        Assert.Contains("/C0 [1 0 0] /C1 [1 0 0]", objects, StringComparison.Ordinal);
        Assert.Contains("/C0 [1 0 0] /C1 [0 1 0]", objects, StringComparison.Ordinal);
        Assert.Contains("/C0 [0 0 1] /C1 [0 0 0]", objects, StringComparison.Ordinal);
        Assert.Contains("/C0 [0 0 0] /C1 [0 0 0]", objects, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R6")]
    public void RadialGradient_IsARadialShadingFromTheFocusToTheCircle()
    {
        var (objects, contents) = SvgPdfWriterTests.Write(Wrap(
            $"<radialGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" cx=\"30\" cy=\"35\" r=\"20\" fx=\"25\">{Stops}</radialGradient>"
            + "<rect width=\"10\" height=\"10\" fill=\"url(#g)\" fill-rule=\"evenodd\" stroke=\"black\"/>"));

        Assert.Contains("/ShadingType 3 /ColorSpace /DeviceRGB /Coords [25 35 0 30 35 20]", objects, StringComparison.Ordinal);

        // Fill first, then the outline; userSpaceOnUse needs no matrix.
        Assert.Equal(
            "q\nq\n0 0 m\n10 0 l\n10 10 l\n0 10 l\nh\nW* n\n/Sh1 sh\nQ\n0 0 0 RG\n1 w\n0 J\n0 j\n4 M\n[] 0 d\n"
            + "0 0 m\n10 0 l\n10 10 l\n0 10 l\nh\nS\nQ\n",
            Assert.Single(contents));
    }

    [Theory]
    [Spec("SVG-001/R6")]
    [InlineData("repeat", "/Encode [0 1 0 1 0 1]")]
    [InlineData("reflect", "/Encode [1 0 0 1 1 0]")]
    public void SpreadMethods_RepeatTheRampAsOftenAsThePathNeeds(string method, string encode)
    {
        // The path runs from 10 to 50; periods of 20 starting at 25 are needed from -1 to 2.
        var (objects, _) = SvgPdfWriterTests.Write(Wrap(
            $"<linearGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" x1=\"25\" x2=\"45\" spreadMethod=\"{method}\">{Stops}</linearGradient>{Rect}"));

        Assert.Contains("/Coords [5 0 65 0] /Domain [-1 2]", objects, StringComparison.Ordinal);
        Assert.Contains("/Domain [-1 2] /Functions [", objects, StringComparison.Ordinal);
        Assert.Contains("/Bounds [0 1] " + encode, objects, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R6")]
    public void RadialSpread_GrowsTheCircleUntilItCoversThePath()
    {
        var (objects, _) = SvgPdfWriterTests.Write(Wrap(
            "<radialGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" cx=\"0\" cy=\"0\" r=\"10\" spreadMethod=\"repeat\">"
            + $"{Stops}</radialGradient><rect width=\"30\" height=\"40\" fill=\"url(#g)\"/>"));

        Assert.Contains("/Coords [0 0 0 0 0 50] /Domain [0 5]", objects, StringComparison.Ordinal);
        Assert.Contains("/Bounds [1 2 3 4]", objects, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R6")]
    public void EqualStopOpacity_IsAConstantAlpha()
    {
        var (objects, contents) = SvgPdfWriterTests.Write(Wrap(
            "<linearGradient id=\"g\"><stop stop-color=\"red\" stop-opacity=\"0.5\"/><stop offset=\"1\" stop-opacity=\"0.5\"/></linearGradient>"
            + "<rect width=\"1\" height=\"1\" fill=\"url(#g)\" fill-opacity=\"0.5\"/>"));

        Assert.Contains("/ca 0.25", objects, StringComparison.Ordinal);
        Assert.DoesNotContain("/SMask", objects, StringComparison.Ordinal);
        Assert.Contains("/GS1 gs\n", Assert.Single(contents), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R6")]
    public void DifferentStopOpacity_IsALuminositySoftMaskWithAGrayShading()
    {
        var (objects, contents) = SvgPdfWriterTests.Write(Wrap(
            $"<linearGradient id=\"g\"><stop stop-color=\"red\"/><stop offset=\"1\" stop-opacity=\"0\"/></linearGradient>{Rect}"));

        Assert.Matches(@"/SM1 << /Type /ExtGState /SMask << /Type /Mask /S /Luminosity /G \d+ 0 R >> >>", objects);
        Assert.Contains("/Group << /S /Transparency /CS /DeviceGray >>", objects, StringComparison.Ordinal);
        Assert.Contains("/ColorSpace /DeviceGray", objects, StringComparison.Ordinal);
        Assert.Contains("/C0 [1] /C1 [0]", objects, StringComparison.Ordinal);
        Assert.Contains(contents, static c => c.Contains("cm\n/SM1 gs\n/Sh1 sh\nQ\n", StringComparison.Ordinal));
    }

    [Fact]
    [Spec("SVG-001/R6")]
    public void Functions_AreWrittenOnceAndTheOutputIsDeterministic()
    {
        var markup = Wrap(
            $"<linearGradient id=\"g\" x2=\"0.5\" spreadMethod=\"reflect\">{Stops}</linearGradient>{Rect}"
            + $"<g opacity=\"0.5\">{Rect}{Rect}</g>");

        var (objects, contents) = SvgPdfWriterTests.Write(markup);

        // One ramp and one reflected ramp, shared by all three rectangles, also from within the group.
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(objects, "/FunctionType 2 "));
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(objects, "/FunctionType 3 "));
        Assert.Contains(contents, static c => c.Contains("/Sh2 sh", StringComparison.Ordinal));
        Assert.Equal(objects, SvgPdfWriterTests.Write(markup).Objects);
    }

    [Fact]
    [Spec("SVG-001/R2")]
    public void Gradients_CompareByValueAndCannotBeChanged()
    {
        var markup = Wrap($"<linearGradient id=\"g\">{Stops}</linearGradient>{Rect}");

        Assert.Equal(SvgDocument.Parse(markup), SvgDocument.Parse(markup));
        Assert.All(
            [typeof(SvgLinearGradient), typeof(SvgRadialGradient), typeof(SvgGradientStop)],
            static type => Assert.All(type.GetProperties(), static property => Assert.False(property.SetMethod?.IsPublic ?? false, property.Name)));
    }

    private static SvgLinearGradient Linear(string body) => Assert.IsType<SvgLinearGradient>(Path(body).Fill!.Gradient);

    private static SvgRadialGradient Radial(string body) => Assert.IsType<SvgRadialGradient>(Path(body).Fill!.Gradient);
}
