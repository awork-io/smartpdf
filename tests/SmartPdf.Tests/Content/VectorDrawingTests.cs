using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Tests.Cos;
using Xunit;

namespace SmartPdf.Tests.Content;

public sealed class VectorDrawingTests
{
    [Fact]
    [Spec("CNT-001/R1")]
    public void GraphicsState_IsSavedChangedAndRestored()
    {
        var content = Write(static builder =>
        {
            builder.SaveState();
            builder.SetLineWidth(0.5);
            builder.SetLineCap(LineCapStyle.Round);
            builder.SetLineJoin(LineJoinStyle.Bevel);
            builder.SetDashPattern([3, 1.5], 2);
            builder.SetDashPattern([]);
            builder.RestoreState();
        });

        Assert.Equal("q\n0.5 w\n1 J\n2 j\n[3 1.5] 2 d\n[] 0 d\nQ\n", content);
    }

    [Fact]
    [Spec("CNT-001/R1")]
    public void ClipRectangle_IntersectsTheClippingPath()
    {
        var builder = new ContentStreamBuilder();

        builder.ClipRectangle(10, 20, 30, 40);

        Assert.Equal("10 20 30 40 re\nW\nn\n", Text(builder));
        Assert.Empty(builder.Painted);
    }

    [Fact]
    [Spec("CNT-001/R1")]
    public void SavedStates_MustBalance()
    {
        var builder = new ContentStreamBuilder();
        Assert.Throws<InvalidOperationException>(builder.RestoreState);

        builder.SaveState();

        Assert.Throws<InvalidOperationException>(() => builder.ToStream());
    }

    [Fact]
    [Spec("CNT-001/R1")]
    public void SavedStates_MustNestWithMarkedContent()
    {
        var builder = new ContentStreamBuilder();
        builder.SaveState();
        builder.BeginArtifact();

        // The state was saved outside the section, so it cannot be restored inside it.
        Assert.Throws<InvalidOperationException>(builder.RestoreState);

        builder.SaveState();

        // The state saved inside the section is still open.
        Assert.Throws<InvalidOperationException>(builder.EndMarkedContent);

        builder.RestoreState();
        builder.EndMarkedContent();
        builder.RestoreState();

        Assert.Equal("q\n/Artifact BMC\nq\nQ\nEMC\nQ\n", Text(builder));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [Spec("CNT-001/R1")]
    public void LineWidth_MustNotBeNegative(double width) =>
        Assert.ThrowsAny<ArgumentException>(() => new ContentStreamBuilder().SetLineWidth(width));

    [Fact]
    [Spec("CNT-001/R1")]
    public void DashPattern_MustHaveALength()
    {
        var builder = new ContentStreamBuilder();

        Assert.ThrowsAny<ArgumentException>(() => builder.SetDashPattern([0, 0]));
        Assert.ThrowsAny<ArgumentException>(() => builder.SetDashPattern([2, -1]));
        Assert.ThrowsAny<ArgumentException>(() => builder.SetDashPattern([2], -1));
        Assert.Equal(string.Empty, Text(builder));
    }

    [Fact]
    [Spec("CNT-001/R2")]
    public void Colors_UseTheOperatorsOfTheirDeviceSpace()
    {
        var builder = new ContentStreamBuilder();

        builder.SetFillColor(ContentColor.Rgb(1, 0.5, 0));
        builder.SetStrokeColor(ContentColor.Rgb(0, 0.25, 1));
        builder.SetFillColor(ContentColor.Gray(0.5));
        builder.SetStrokeColor(default);

        Assert.False(builder.UsesDeviceCmyk);
        builder.SetFillColor(ContentColor.Cmyk(0, 0.1, 0.2, 0.3));
        builder.SetStrokeColor(ContentColor.Cmyk(1, 0, 0, 0));

        Assert.True(builder.UsesDeviceCmyk);
        Assert.Equal("1 0.5 0 rg\n0 0.25 1 RG\n0.5 g\n0 G\n0 0.1 0.2 0.3 k\n1 0 0 0 K\n", Text(builder));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    [Spec("CNT-001/R2")]
    public void ColorComponentsAndOpacity_MustBeBetweenZeroAndOne(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentColor.Gray(value));
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentColor.Rgb(0, value, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentColor.Cmyk(0, 0, 0, value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContentStreamBuilder().SetOpacity(value, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContentStreamBuilder().SetOpacity(1, value));
    }

    [Fact]
    [Spec("CNT-001/R2")]
    public void Opacity_RegistersOneGraphicsStatePerPair()
    {
        var builder = new ContentStreamBuilder();

        builder.SetOpacity(0.5, 1);
        builder.SetOpacity(1, 0.25);
        builder.SetOpacity(0.5, 1);
        builder.SetOpacity(0.500001, 1);

        Assert.Equal("/GS1 gs\n/GS2 gs\n/GS1 gs\n/GS1 gs\n", Text(builder));
        Assert.Equal(
            "<< /GS1 << /Type /ExtGState /ca 0.5 /CA 1 >> /GS2 << /Type /ExtGState /ca 1 /CA 0.25 >> >>",
            CosText.Serialize(builder.GraphicsStates));
    }

    [Theory]
    [InlineData((int)PathPaint.Fill, "f")]
    [InlineData((int)PathPaint.Stroke, "S")]
    [InlineData((int)PathPaint.FillAndStroke, "B")]
    [Spec("CNT-001/R3")]
    public void Rectangle_IsFilledAndOrStroked(int paint, string paintOperator)
    {
        var builder = new ContentStreamBuilder();

        builder.DrawRectangle(10, 20, 30, 40, (PathPaint)paint);

        Assert.Equal($"10 20 30 40 re\n{paintOperator}\n", Text(builder));
        Assert.False(Assert.Single(builder.Painted).IsMarked);
    }

    [Fact]
    [Spec("CNT-001/R3")]
    public void RoundedRectangle_HasFourBezierCorners()
    {
        var builder = new ContentStreamBuilder();

        builder.DrawRoundedRectangle(0, 0, 100, 50, 10, PathPaint.Fill);

        // Control points sit 10 × (1 − 0.5522847498) = 4.4772 from each corner.
        Assert.Equal(
            "10 0 m\n90 0 l\n95.5228 0 100 4.4772 100 10 c\n"
            + "100 40 l\n100 45.5228 95.5228 50 90 50 c\n"
            + "10 50 l\n4.4772 50 0 45.5228 0 40 c\n"
            + "0 10 l\n0 4.4772 4.4772 0 10 0 c\nh\nf\n",
            Text(builder));
        Assert.Single(builder.Painted);
    }

    [Fact]
    [Spec("CNT-001/R3")]
    public void RoundedRectangle_RadiusIsLimitedToHalfTheShorterSide()
    {
        var builder = new ContentStreamBuilder();

        builder.DrawRoundedRectangle(0, 0, 40, 20, 999, PathPaint.Stroke);

        Assert.StartsWith("10 0 m\n30 0 l\n", Text(builder), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNT-001/R3")]
    public void RoundedRectangle_WithoutRadiusIsAPlainRectangle()
    {
        var builder = new ContentStreamBuilder();

        builder.DrawRoundedRectangle(1, 2, 3, 4, 0, PathPaint.Fill);

        Assert.Equal("1 2 3 4 re\nf\n", Text(builder));
    }

    [Fact]
    [Spec("CNT-001/R3")]
    public void Shapes_RejectNegativeSizes()
    {
        var builder = new ContentStreamBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.DrawRectangle(0, 0, -1, 1, PathPaint.Fill));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.DrawRoundedRectangle(0, 0, 1, -1, 1, PathPaint.Fill));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.DrawRoundedRectangle(0, 0, 1, 1, -1, PathPaint.Fill));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.ClipRectangle(0, 0, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.DrawBorders(0, 0, 1, 1, left: new BorderSide(-1, default)));
        Assert.Empty(builder.Painted);
        Assert.Equal(string.Empty, Text(builder));
    }

    [Fact]
    [Spec("CNT-001/R3")]
    public void Line_IsStroked()
    {
        var builder = new ContentStreamBuilder();

        builder.DrawLine(10, 20, 110, 20);

        Assert.Equal("10 20 m\n110 20 l\nS\n", Text(builder));
        Assert.Single(builder.Painted);
    }

    [Fact]
    [Spec("CNT-001/R3")]
    public void Borders_AreFilledInsideTheBoxWithoutOverlap()
    {
        var builder = new ContentStreamBuilder();
        var red = ContentColor.Rgb(1, 0, 0);

        builder.DrawBorders(
            10, 10, 100, 50,
            top: new BorderSide(1, red),
            right: new BorderSide(2, default),
            bottom: new BorderSide(3, red),
            left: new BorderSide(4, default));

        // Top and bottom take the full width; left and right fill the height between them.
        Assert.Equal(
            "q\n1 0 0 rg\n10 59 100 1 re\nf\n0 g\n108 13 2 46 re\nf\n1 0 0 rg\n10 10 100 3 re\nf\n0 g\n10 13 4 46 re\nf\nQ\n",
            Text(builder));
        Assert.Equal(4, builder.Painted.Count);
    }

    [Fact]
    [Spec("CNT-001/R3")]
    public void Borders_OnlyPaintSidesWithAWidth()
    {
        var builder = new ContentStreamBuilder();

        builder.DrawBorders(0, 0, 10, 10);
        builder.DrawBorders(0, 0, 10, 10, bottom: new BorderSide(1, ContentColor.Cmyk(0, 0, 0, 1)));

        Assert.Equal("q\n0 0 0 1 k\n0 0 10 1 re\nf\nQ\n", Text(builder));
        Assert.True(builder.UsesDeviceCmyk);
    }

    [Fact]
    [Spec("CNT-001/R3")]
    public void Borders_WiderThanTheBoxStayInside()
    {
        var builder = new ContentStreamBuilder();
        var side = new BorderSide(8, default);

        builder.DrawBorders(0, 0, 10, 10, side, side, side, side);

        // The top takes 8 of the 10 points, the bottom the rest, and nothing is left for the sides.
        Assert.Equal("q\n0 g\n0 2 10 8 re\nf\n0 g\n0 0 10 2 re\nf\nQ\n", Text(builder));
    }

    [Fact]
    [Spec("CNT-001/R4")]
    public void EveryPaintOperation_RecordsWhetherItIsMarked()
    {
        var builder = new ContentStreamBuilder();
        builder.BeginArtifact();
        builder.DrawRectangle(0, 0, 1, 1, PathPaint.Fill);
        builder.DrawRoundedRectangle(0, 0, 4, 4, 1, PathPaint.Stroke);
        builder.DrawLine(0, 0, 1, 1);
        builder.DrawBorders(0, 0, 4, 4, top: new BorderSide(1, default));
        builder.EndMarkedContent();

        Assert.False(builder.HasUnmarkedContent);
        builder.DrawLine(0, 0, 1, 1);

        Assert.True(builder.HasUnmarkedContent);
        Assert.Equal([true, true, true, true, false], builder.Painted.Select(static p => p.IsMarked));
    }

    private static string Write(Action<ContentStreamBuilder> draw)
    {
        var builder = new ContentStreamBuilder();
        draw(builder);
        return Text(builder);
    }

    private static string Text(ContentStreamBuilder builder) => CosText.Latin1(builder.ToStream().Data);
}
