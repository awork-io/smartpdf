using System.Text.RegularExpressions;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Svg;
using Xunit;
using static SmartPdf.Tests.Svg.SvgSample;

namespace SmartPdf.Tests.Svg;

public sealed class SvgClipPathTests
{
    private const string Square = "<clipPath id=\"c\"><rect width=\"10\" height=\"10\"/></clipPath>";

    [Fact]
    [Spec("SVG-001/R8")]
    public void ClippedShape_IsAPdfClipPathInItsGraphicsState()
    {
        var (_, contents) = SvgPdfWriterTests.Write(Wrap($"<defs>{Square}</defs><rect width=\"20\" height=\"20\" clip-path=\"url(#c)\"/>"));

        Assert.Equal("q\n0 0 m\n10 0 l\n10 10 l\n0 10 l\nh\nW n\n0 0 0 rg\n0 0 m\n20 0 l\n20 20 l\n0 20 l\nh\nf\nQ\n", Assert.Single(contents));
    }

    [Theory]
    [Spec("SVG-001/R8")]
    [InlineData("<clipPath id=\"c\"><rect width=\"10\" height=\"10\" clip-rule=\"evenodd\"/></clipPath>", "W* n")]
    [InlineData("<clipPath id=\"c\" clip-rule=\"evenodd\"><path d=\"M0 0h10v10z\"/></clipPath>", "W* n")]
    [InlineData("<clipPath id=\"c\"><path d=\"M0 0h10v10z\" style=\"clip-rule: evenodd\"/></clipPath>", "W* n")]
    [InlineData("<clipPath id=\"c\"><path d=\"M0 0h10v10z\" fill-rule=\"evenodd\"/></clipPath>", "W n")]
    public void ClipRule_DecidesTheOperator(string clipPath, string operation)
    {
        var (_, contents) = SvgPdfWriterTests.Write(Wrap($"{clipPath}<rect width=\"20\" height=\"20\" clip-path=\"url(#c)\"/>"));

        Assert.Contains($"h\n{operation}\n", Assert.Single(contents), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R8")]
    public void ClippedGroup_SharesOneClipPath()
    {
        var markup = $"{Square}<g clip-path=\"url(#c)\"><rect width=\"20\" height=\"20\"/><circle r=\"9\"/></g>";

        var group = Assert.IsType<SvgGroupCommand>(Assert.Single(Clean(markup).Commands));
        var (objects, contents) = SvgPdfWriterTests.Write(Wrap(markup));

        Assert.Equal(1, group.Opacity);
        Assert.Equal(2, group.Commands.Count);
        Assert.Single(group.Clip!.Shapes);
        var content = Assert.Single(contents);
        Assert.Equal(1, Regex.Count(content, "W n"));
        Assert.DoesNotContain("/Group", objects, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R8")]
    public void TranslucentClippedGroup_ClipsTheTransparencyGroup()
    {
        var (objects, contents) = SvgPdfWriterTests.Write(Wrap(
            $"{Square}<g clip-path=\"url(#c)\" opacity=\"0.5\"><rect width=\"20\" height=\"20\"/><circle r=\"9\"/></g>"));

        Assert.Contains("/Group << /S /Transparency >>", objects, StringComparison.Ordinal);
        Assert.Contains("W n\n/GS1 gs\n/G1 Do\nQ\n", contents[^1], StringComparison.Ordinal);
    }

    // The point of the clip shape that was (x, y) in the clipPath, in viewport coordinates.
    [Theory]
    [Spec("SVG-001/R8")]
    [InlineData("userSpaceOnUse", "", "", "", 10, 10)]
    [InlineData("userSpaceOnUse", "transform=\"translate(100 0)\"", "", "", 110, 10)]
    [InlineData("userSpaceOnUse", "", "transform=\"scale(2)\"", "transform=\"translate(1 2)\"", 22, 24)]
    [InlineData("userSpaceOnUse", "transform=\"translate(100 0)\"", "transform=\"scale(2)\"", "", 120, 20)]
    public void UserSpaceUnits_FollowTheTransforms(
        string units, string element, string clipPath, string shape, double x, double y)
    {
        var graphic = Clean(
            $"<clipPath id=\"c\" clipPathUnits=\"{units}\" {clipPath}><rect width=\"10\" height=\"10\" {shape}/></clipPath>"
            + $"<rect width=\"50\" height=\"50\" clip-path=\"url(#c)\" {element}/>");

        var clip = Assert.Single(Assert.Single(graphic.Commands).Clip!.Shapes);
        Assert.Equal(new SvgPoint(x, y), clip.Transform.Apply(new SvgPoint(10, 10)));
    }

    [Theory]
    [Spec("SVG-001/R8")]
    [InlineData("width=\"0.5\" height=\"1\"")]
    [InlineData("width=\"50%\" height=\"100%\"")]
    public void BoundingBoxUnits_AreFractionsOfTheElement(string size)
    {
        var graphic = Clean(
            $"<clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect {size}/></clipPath>"
            + "<rect x=\"10\" y=\"20\" width=\"40\" height=\"30\" clip-path=\"url(#c)\" transform=\"translate(5 0)\"/>");

        var clip = Assert.Single(Assert.Single(graphic.Commands).Clip!.Shapes);
        Assert.Equal(new SvgPoint(15, 20), clip.Transform.Apply(clip.Segments[0].End));
        Assert.Equal(new SvgPoint(35, 50), clip.Transform.Apply(clip.Segments[2].End));
    }

    // Unpainted shapes and the children's own transforms belong to the bounding box, hidden subtrees do not.
    [Fact]
    [Spec("SVG-001/R8")]
    public void BoundingBoxOfAGroup_CoversItsGeometry()
    {
        var graphic = Clean(
            "<clipPath id=\"c\" clipPathUnits=\"objectBoundingBox\"><rect width=\"1\" height=\"1\"/></clipPath>"
            + "<g clip-path=\"url(#c)\" transform=\"rotate(30)\"><rect x=\"10\" y=\"10\" width=\"10\" height=\"10\"/>"
            + "<rect width=\"10\" height=\"10\" fill=\"none\" transform=\"translate(40 30)\"/>"
            + "<rect x=\"90\" width=\"5\" height=\"5\" display=\"none\"/></g>");

        var command = Assert.IsType<SvgPathCommand>(Assert.Single(graphic.Commands));
        var clip = Assert.Single(command.Clip!.Shapes);
        var element = SvgDocument.Parse(Wrap("<rect width=\"1\" height=\"1\" transform=\"rotate(30)\"/>"));
        var rotate = Assert.IsType<SvgPathCommand>(Assert.Single(element.Commands)).Transform;
        Assert.Equal(Point(rotate.Apply(new SvgPoint(10, 10))), Point(clip.Transform.Apply(new SvgPoint(0, 0))));
        Assert.Equal(Point(rotate.Apply(new SvgPoint(50, 40))), Point(clip.Transform.Apply(new SvgPoint(1, 1))));
    }

    [Fact]
    [Spec("SVG-001/R8")]
    public void SeveralShapes_RunTheSameWayRound()
    {
        // The second triangle runs the other way; together with nonzero they would cancel where they overlap.
        var (_, contents) = SvgPdfWriterTests.Write(Wrap(
            "<clipPath id=\"c\"><polygon points=\"0,0 10,0 10,10\"/><polygon points=\"0,0 10,10 10,0\"/></clipPath>"
            + "<rect width=\"20\" height=\"20\" clip-path=\"url(#c)\"/>"));

        Assert.Contains(
            "q\n0 0 m\n10 0 l\n10 10 l\nh\n10 0 m\n10 10 l\n0 0 l\nh\nW n\n", Assert.Single(contents), StringComparison.Ordinal);
    }

    // Illustrator writes clip paths this way.
    [Fact]
    [Spec("SVG-001/R8")]
    public void UseInAClipPath_NamesAShape()
    {
        var graphic = Clean(
            "<defs><rect id=\"s\" width=\"10\" height=\"10\" transform=\"scale(2)\" clip-rule=\"evenodd\"/></defs>"
            + "<clipPath id=\"c\"><use xlink:href=\"#s\" x=\"5\" style=\"overflow: visible\"/></clipPath>"
            + "<rect width=\"50\" height=\"50\" clip-path=\"url(#c)\"/>");
        var broken = SvgDocument.Parse(Wrap(
            "<g id=\"g\"/><clipPath id=\"c\"><use href=\"#g\"/></clipPath><rect width=\"5\" height=\"5\" clip-path=\"url(#c)\"/>"));

        var shape = Assert.Single(Assert.Single(graphic.Commands).Clip!.Shapes);
        Assert.Equal(new SvgPoint(25, 20), shape.Transform.Apply(new SvgPoint(10, 10)));
        Assert.Equal(SvgFillRule.EvenOdd, shape.Rule);
        Assert.Equal("SPDF-SVG-014", Assert.Single(broken.Diagnostics).Code);
        Assert.Null(Assert.Single(broken.Commands).Clip);
    }

    [Fact]
    [Spec("SVG-001/R8")]
    public void UseAndRoot_CanBeClipped()
    {
        var graphic = Clean($"{Square}<rect id=\"r\" width=\"20\" height=\"20\"/><use href=\"#r\" x=\"5\" clip-path=\"url(#c)\"/>");
        var root = SvgDocument.Parse(Wrap($"{Square}<rect width=\"20\" height=\"20\"/>", "viewBox=\"0 0 100 100\" clip-path=\"url(#c)\""));

        // The x of a use element moves its clip path with it.
        Assert.Equal(new SvgPoint(5, 0), Assert.Single(graphic.Commands[1].Clip!.Shapes).Transform.Apply(new SvgPoint(0, 0)));
        Assert.Null(graphic.Commands[0].Clip);
        Assert.NotNull(Assert.Single(root.Commands).Clip);
        Assert.Empty(root.Diagnostics);
    }

    [Theory]
    [Spec("SVG-001/R8")]
    [InlineData("url(#missing)", "SPDF-SVG-014")]
    [InlineData("url(#shape)", "SPDF-SVG-014")]
    [InlineData("url(other.svg#c)", "SPDF-SVG-014")]
    [InlineData("circle(40%)", "SPDF-SVG-011")]
    public void UnusableReference_IsReportedAndNothingIsClipped(string value, string code)
    {
        var graphic = SvgDocument.Parse(Wrap($"<rect id=\"shape\" width=\"5\" height=\"5\" style=\"clip-path: {value}\"/>"));

        var warning = Assert.Single(graphic.Diagnostics);
        Assert.Equal((code, DiagnosticSeverity.Warning, "/svg/rect[1]"), (warning.Code, warning.Severity, warning.Path));
        Assert.Null(Assert.Single(graphic.Commands).Clip);
    }

    [Theory]
    [Spec("SVG-001/R8")]
    [InlineData("<rect width=\"10\" height=\"10\" clip-path=\"url(#other)\"/>", "SPDF-SVG-011", true)]
    [InlineData("<rect width=\"10\" height=\"10\"/><text>x</text>", "SPDF-SVG-010", true)]
    [InlineData("<g><rect width=\"10\" height=\"10\"/></g>", "SPDF-SVG-010", false)]
    [InlineData("<rect width=\"10\" height=\"10\" clip-rule=\"evenodd\"/><circle r=\"3\"/>", "SPDF-SVG-011", true)]
    public void UnsupportedConstructs_AreWarnings(string body, string code, bool clipped)
    {
        var graphic = SvgDocument.Parse(Wrap($"<clipPath id=\"c\">{body}</clipPath><rect width=\"5\" height=\"5\" clip-path=\"url(#c)\"/>"));

        Assert.Equal(code, Assert.Single(graphic.Diagnostics).Code);
        Assert.Equal(clipped, Assert.Single(graphic.Commands).Clip is not null);
    }

    [Theory]
    [Spec("SVG-001/R8")]
    [InlineData("<clipPath id=\"c\"/>")]
    [InlineData("<clipPath id=\"c\"><rect width=\"0\" height=\"10\"/></clipPath>")]
    [InlineData("<clipPath id=\"c\"><rect width=\"10\" height=\"10\" display=\"none\"/></clipPath>")]
    public void EmptyClipPath_HidesTheElement(string clipPath)
    {
        Assert.Empty(Clean($"{clipPath}<rect width=\"5\" height=\"5\" clip-path=\"url(#c)\"/>").Commands);
    }

    [Fact]
    [Spec("SVG-001/R8")]
    public void UnusedClipPaths_AreSilent()
    {
        Assert.Single(Clean($"{Square}<defs><clipPath id=\"d\"><rect width=\"1\" height=\"1\"/></clipPath></defs><circle r=\"3\"/>").Commands);
    }

    [Fact]
    [Spec("SVG-001/R8")]
    public void DeeplyNestedClips_StayWithinTheNestingLimitOfPdfA()
    {
        var markup = Square + string.Concat(Enumerable.Repeat("<g clip-path=\"url(#c)\"><circle r=\"2\"/>", 60))
            + string.Concat(Enumerable.Repeat("</g>", 60));

        var (_, contents) = SvgPdfWriterTests.Write(Wrap(markup));

        foreach (var content in contents)
        {
            var (depth, deepest) = (0, 0);
            foreach (var line in content.Split('\n'))
            {
                depth += line == "q" ? 1 : line == "Q" ? -1 : 0;
                deepest = Math.Max(deepest, depth);
            }

            Assert.Equal(0, depth);
            Assert.InRange(deepest, 1, 28);
        }
    }

    [Fact]
    [Spec("SVG-001/R8")]
    public void ClipPathsUsedTooOften_StopAtTheLimit()
    {
        var clip = $"<clipPath id=\"c\"><path d=\"M0 0 {string.Concat(Enumerable.Repeat("l1 1 ", 20_000))}\"/></clipPath>";
        var shapes = string.Concat(Enumerable.Repeat("<rect width=\"5\" height=\"5\" clip-path=\"url(#c)\"/>", 100));

        Assert.False(SvgDocument.TryParse(Wrap(clip + shapes), out var graphic));
        Assert.Contains(graphic.Diagnostics, static diagnostic => diagnostic.Code == "SPDF-SVG-015");
    }
}
