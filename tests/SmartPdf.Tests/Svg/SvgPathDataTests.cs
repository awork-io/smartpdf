using SmartPdf.Svg;
using Xunit;
using static SmartPdf.Tests.Svg.SvgSample;

namespace SmartPdf.Tests.Svg;

public sealed class SvgPathDataTests
{
    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData("M10 20 L30 40", "M 10 20 L 30 40")]
    [InlineData("m10 20 l30 40", "M 10 20 L 40 60")]
    [InlineData("M10 20 30 40 50 60", "M 10 20 L 30 40 L 50 60")]
    [InlineData("m10 20 30 40", "M 10 20 L 40 60")]
    [InlineData("M10 10 H30 V40 h-5 v-5", "M 10 10 L 30 10 L 30 40 L 25 40 L 25 35")]
    [InlineData("M10 10 L20 10 L20 20 Z", "M 10 10 L 20 10 L 20 20 Z")]
    [InlineData("M10 10 h10 v10 z l5 5", "M 10 10 L 20 10 L 20 20 Z M 10 10 L 15 15")]
    [InlineData("M10 10 h10 z m1 1 h2", "M 10 10 L 20 10 Z M 11 11 L 13 11")]
    [InlineData("M0 0 C1 2 3 4 5 6", "M 0 0 C 1 2 3 4 5 6")]
    [InlineData("M10 10 c1 2 3 4 5 6", "M 10 10 C 11 12 13 14 15 16")]
    [InlineData("M0 0 C0 10 10 10 10 0 S20 -10 20 0", "M 0 0 C 0 10 10 10 10 0 C 10 -10 20 -10 20 0")]
    [InlineData("M0 0 L10 0 S20 10 20 0", "M 0 0 L 10 0 C 10 0 20 10 20 0")]
    [InlineData("M0 0 Q15 30 30 0", "M 0 0 C 10 20 20 20 30 0")]
    [InlineData("M0 0 q15 30 30 0 t30 0", "M 0 0 C 10 20 20 20 30 0 C 40 -20 50 -20 60 0")]
    [InlineData("M0 0 T30 0", "M 0 0 C 0 0 10 0 30 0")]
    [InlineData("M.5.5L1-2", "M 0.5 0.5 L 1 -2")]
    [InlineData("M1e1,2E+1 L-1.5e-1 0", "M 10 20 L -0.15 0")]
    public void PathCommands_BecomeAbsoluteSegments(string data, string expected) =>
        Assert.Equal(expected, Describe(Path($"<path d=\"{data}\"/>")));

    [Fact]
    [Spec("SVG-001/R1")]
    public void Arc_BecomesCubicCurvesThatEndExactly()
    {
        // A half circle of radius 10 around (10, 0), sweeping clockwise on screen: over the top.
        var path = Path("<path d=\"M0 0 A10 10 0 0 1 20 0\"/>");

        Assert.Equal("M 0 0 C 0 -5.52 4.48 -10 10 -10 C 15.52 -10 20 -5.52 20 0", Describe(path));
    }

    // From (0, 0) to (10, 10) with radius 10, the two possible centers are (10, 0) and (0, 10). The flags pick the
    // center and the direction, so each of the four arcs has its own point half way along.
    [Theory]
    [Spec("SVG-001/R1")]
    [InlineData(0, 0, 2.93, 7.07)]
    [InlineData(0, 1, 7.07, 2.93)]
    [InlineData(1, 0, -7.07, 17.07)]
    [InlineData(1, 1, 17.07, -7.07)]
    public void ArcFlags_ChooseOneOfTheFourArcs(int largeArc, int sweep, double middleX, double middleY)
    {
        // The flags are written without separators, which the grammar allows.
        var path = Path($"<path d=\"M0 0 A10 10 0 {largeArc}{sweep}10 10\"/>");

        var curves = path.Segments.Count - 1;
        Assert.Equal(largeArc == 1 ? 3 : 1, curves);
        var middle = At(path.Segments[curves / 2].End, path.Segments[(curves / 2) + 1], 0.5);
        Assert.Equal(middleX, middle.X, 1);
        Assert.Equal(middleY, middle.Y, 1);
        Assert.Equal(new SvgPoint(10, 10), path.Segments[^1].End);
    }

    [Fact]
    [Spec("SVG-001/R1")]
    public void Arc_HandlesDegenerateRadiiAsTheSpecificationSays()
    {
        Assert.Equal("M 0 0 L 10 0", Describe(Path("<path d=\"M0 0 A0 5 0 0 1 10 0\"/>")));
        Assert.Equal("M 0 0 L 10 0", Describe(Path("<path d=\"M0 0 A5 5 0 0 1 0 0 L10 0\"/>")));

        // Radii too small are scaled up until the arc reaches the end point: here to a half circle of radius 10.
        var scaled = Path("<path d=\"M0 0 A1 1 0 0 1 20 0\"/>");
        Assert.Equal(new SvgPoint(20, 0), scaled.Segments[^1].End);
        Assert.Contains(scaled.Segments, static segment => Math.Abs(segment.End.Y + 10) < 0.01);
    }

    [Fact]
    [Spec("SVG-001/R1")]
    public void Arc_AppliesTheAxisRotation()
    {
        // An ellipse rotated by 90° has its long axis vertical.
        var path = Path("<path d=\"M0 0 A20 10 90 0 1 20 0\"/>");

        Assert.Contains(path.Segments, static segment => Math.Abs(segment.End.Y + 20) < 0.01);
    }

    private static SvgPoint At(SvgPoint from, SvgPathSegment curve, double t)
    {
        var u = 1 - t;
        double Bezier(double a, double b, double c, double d) => (u * u * u * a) + (3 * u * u * t * b) + (3 * u * t * t * c) + (t * t * t * d);
        return new SvgPoint(
            Bezier(from.X, curve.Control1.X, curve.Control2.X, curve.End.X),
            Bezier(from.Y, curve.Control1.Y, curve.Control2.Y, curve.End.Y));
    }
}
