using SmartPdf.Core.Diagnostics;
using SmartPdf.Svg;
using Xunit;
using static SmartPdf.Tests.Svg.SvgSample;

namespace SmartPdf.Tests.Svg;

public sealed class SvgDiagnosticsTests
{
    private const string Square = "<rect width=\"10\" height=\"10\"/>";

    [Theory]
    [Spec("SVG-001/R2")]
    [InlineData(null, "SPDF-SVG-001")]
    [InlineData("", "SPDF-SVG-001")]
    [InlineData("not xml", "SPDF-SVG-001")]
    [InlineData("<svg><rect></svg>", "SPDF-SVG-001")]
    [InlineData("<!DOCTYPE svg [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><svg>&x;</svg>", "SPDF-SVG-001")]
    [InlineData("<html/>", "SPDF-SVG-002")]
    [InlineData("<svg xmlns=\"urn:other\"/>", "SPDF-SVG-002")]
    [InlineData("<svg viewBox=\"0 0 0 10\"/>", "SPDF-SVG-003")]
    [InlineData("<svg viewBox=\"1 2 3\"/>", "SPDF-SVG-003")]
    [InlineData("<svg width=\"0\" height=\"10\"/>", "SPDF-SVG-003")]
    [InlineData("<svg width=\"9999999\" height=\"10\"/>", "SPDF-SVG-003")]
    public void UnreadableInput_FailsWithOneError(string? markup, string code)
    {
        Assert.False(SvgDocument.TryParse(markup, out var graphic));

        var diagnostic = Assert.Single(graphic.Diagnostics);
        Assert.Equal((code, DiagnosticSeverity.Error, "SVG-001/R2"), (diagnostic.Code, diagnostic.Severity, diagnostic.RequirementId));
        Assert.NotNull(diagnostic.FixHint);
        Assert.Empty(graphic.Commands);
        Assert.Equal((0, 0), (graphic.Width, graphic.Height));
    }

    [Theory]
    [Spec("SVG-001/R2")]
    [InlineData("filter")]
    [InlineData("mask")]
    [InlineData("clipPath")]
    [InlineData("foreignObject")]
    [InlineData("text")]
    [InlineData("image")]
    [InlineData("style")]
    [InlineData("svg")]
    public void UnsupportedElements_AreListedAndTheRestIsDrawn(string name)
    {
        var graphic = SvgDocument.Parse(Wrap($"<{name}/>{Square}"));

        var diagnostic = Assert.Single(graphic.Diagnostics);
        Assert.Equal(("SPDF-SVG-010", DiagnosticSeverity.Warning, $"/svg/{name}[1]"), (diagnostic.Code, diagnostic.Severity, diagnostic.Path));
        Assert.Contains(name, diagnostic.Message, StringComparison.Ordinal);
        Assert.Single(graphic.Commands);
    }

    [Fact]
    [Spec("SVG-001/R2")]
    public void UnsupportedDefinitions_AreListedToo()
    {
        var graphic = SvgDocument.Parse(Wrap($"<defs><filter id=\"f\"/><mask id=\"m\"/></defs>{Square}"));

        Assert.Equal(["/svg/defs[1]/filter", "/svg/defs[1]/mask"], graphic.Diagnostics.Select(static d => d.Path));
    }

    [Theory]
    [Spec("SVG-001/R2")]
    [InlineData("filter=\"url(#f)\"")]
    [InlineData("mask=\"url(#m)\"")]
    [InlineData("clip-path=\"url(#c)\"")]
    [InlineData("marker-end=\"url(#a)\"")]
    [InlineData("style=\"mix-blend-mode: multiply\"")]
    [InlineData("fill=\"url(#gradient)\" stroke=\"black\"")]
    public void UnsupportedProperties_AreListedAndTheShapeIsDrawn(string attribute)
    {
        Assert.True(SvgDocument.TryParse(Wrap($"<rect width=\"1\" height=\"1\" {attribute}/>"), out var graphic));

        Assert.Equal("SPDF-SVG-011", Assert.Single(graphic.Diagnostics).Code);
        Assert.Single(graphic.Commands);
    }

    [Theory]
    [Spec("SVG-001/R2")]
    [InlineData("<rect width=\"1\" height=\"1\" fill=\"chartreux\"/>", "SPDF-SVG-012", 1)]
    [InlineData("<rect width=\"1\" height=\"1\" transform=\"rotate(1 2)\"/>", "SPDF-SVG-012", 1)]
    [InlineData("<rect width=\"1\" height=\"1\" stroke-linecap=\"7\"/>", "SPDF-SVG-012", 1)]
    [InlineData("<rect width=\"-1\" height=\"1\"/>", "SPDF-SVG-012", 0)]
    [InlineData("<rect width=\"1\" height=\"1\" transform=\"scale(1e7) scale(1e7)\"/>", "SPDF-SVG-012", 0)]
    [InlineData("<path d=\"M0 0 l9e6 0 l9e6 0 v1\"/>", "SPDF-SVG-012", 0)]
    [InlineData("<path d=\"M0 0 L10 0 L10 10 L oops\"/>", "SPDF-SVG-013", 1)]
    [InlineData("<path d=\"L1 1\"/>", "SPDF-SVG-013", 0)]
    [InlineData("<use href=\"#missing\"/>", "SPDF-SVG-014", 0)]
    [InlineData("<use href=\"other.svg#a\"/>", "SPDF-SVG-014", 0)]
    public void BadValues_AreReportedAndNothingThrows(string body, string code, int commands)
    {
        var graphic = SvgDocument.Parse(Wrap(body));

        Assert.Equal(code, Assert.Single(graphic.Diagnostics).Code);
        Assert.Equal(commands, graphic.Commands.Count);
    }

    [Fact]
    [Spec("SVG-001/R2")]
    public void PathData_IsDrawnUpToTheFirstError()
    {
        var graphic = SvgDocument.Parse(Wrap("<path d=\"M0 0 L10 0 L10 10 L oops L5 5\"/>"));

        var path = Assert.IsType<SvgPathCommand>(Assert.Single(graphic.Commands));
        Assert.Equal("M 0 0 L 10 0 L 10 10", Describe(path));
    }

    [Theory]
    [Spec("SVG-001/R2")]
    [InlineData("<use id=\"a\" href=\"#a\"/>")]
    [InlineData("<g id=\"g\"><use href=\"#g\"/></g>")]
    [InlineData("<defs><g id=\"a\"><use href=\"#b\"/></g><g id=\"b\"><use href=\"#a\"/></g></defs><use href=\"#a\"/>")]
    public void UseCycles_AreReported(string body)
    {
        var graphic = SvgDocument.Parse(Wrap(body));

        Assert.Equal("SPDF-SVG-014", Assert.Single(graphic.Diagnostics).Code);
    }

    [Fact]
    [Spec("SVG-001/R2")]
    public void UseThatMultipliesItself_IsStopped()
    {
        // Ten levels of ten references each would be ten billion squares.
        var levels = string.Concat(Enumerable.Range(1, 10).Select(static level =>
            $"<g id=\"l{level}\">{string.Concat(Enumerable.Repeat($"<use href=\"#l{level - 1}\"/>", 10))}</g>"));

        var parsed = SvgDocument.TryParse(Wrap($"<defs><rect id=\"l0\" width=\"1\" height=\"1\"/>{levels}</defs><use href=\"#l10\"/>"), out var graphic);

        Assert.False(parsed);
        Assert.Contains(graphic.Diagnostics, static d => d.Code == "SPDF-SVG-015");
    }

    [Fact]
    [Spec("SVG-001/R2")]
    public void UseOfAHugeAttributeManyTimes_IsStopped()
    {
        var uses = string.Concat(Enumerable.Repeat("<use href=\"#p\"/>", 1000));

        var parsed = SvgDocument.TryParse(Wrap($"<defs><path id=\"p\" d=\"{new string(' ', 100_000)}\"/></defs>{uses}"), out var graphic);

        Assert.False(parsed);
        Assert.Equal("SPDF-SVG-015", Assert.Single(graphic.Diagnostics).Code);
    }

    [Fact]
    [Spec("SVG-001/R2")]
    public void VeryDeepNesting_IsStoppedWithoutOverflowing()
    {
        const int Depth = 20_000;
        var body = string.Concat(Enumerable.Repeat("<g>", Depth)) + Square + string.Concat(Enumerable.Repeat("</g>", Depth));

        Assert.False(SvgDocument.TryParse(Wrap(body), out var graphic));
        Assert.Equal("SPDF-SVG-015", Assert.Single(graphic.Diagnostics).Code);
    }

    // Each input ends in broken XML. SPDF-SVG-015 instead of SPDF-SVG-001 shows that reading stopped at the limit,
    // before the whole document was turned into a tree.
    [Theory]
    [Spec("SVG-001/R2")]
    [InlineData("<g/>", 100_001)]
    [InlineData("<g>", 65)]
    [InlineData("<title>", 65)]
    [InlineData(" ", (16 * 1024 * 1024) + 1)]
    public void InputOverALimit_IsRefusedBeforeItIsReadCompletely(string unit, int count)
    {
        var markup = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1 1\">" + string.Concat(Enumerable.Repeat(unit, count)) + "<broken";

        Assert.False(SvgDocument.TryParse(markup, out var graphic));
        Assert.Empty(graphic.Commands);
        Assert.Equal("SPDF-SVG-015", Assert.Single(graphic.Diagnostics).Code);
    }

    [Fact]
    [Spec("SVG-001/R2")]
    public void InputAtTheLimits_IsRead()
    {
        // 100,000 elements with the root, and a path 64 levels below it.
        var nested = string.Concat(Enumerable.Repeat("<g>", 63)) + Square + string.Concat(Enumerable.Repeat("</g>", 63));
        var body = nested + string.Concat(Enumerable.Repeat("<title/>", 100_000 - 65));

        Assert.True(SvgDocument.TryParse(Wrap(body), out var graphic));
        Assert.Single(graphic.Commands);
    }

    [Fact]
    [Spec("SVG-001/R2")]
    public void MissingSize_IsAWarningWithADefault()
    {
        Assert.True(SvgDocument.TryParse($"<svg>{Square}</svg>", out var graphic));

        Assert.Equal((300, 150), (graphic.Width, graphic.Height));
        Assert.Equal("SPDF-SVG-004", Assert.Single(graphic.Diagnostics).Code);
    }

    [Fact]
    [Spec("SVG-001/R2")]
    public void DisplayList_ComparesByValueAndCannotBeChanged()
    {
        var markup = Wrap($"<g opacity=\"0.5\">{Square}<circle r=\"5\" stroke=\"red\" stroke-dasharray=\"1\"/></g><filter/>");

        var (first, second) = (SvgDocument.Parse(markup), SvgDocument.Parse(markup));

        Assert.Equal(first, second);
        Assert.All(
            [typeof(SvgGraphic), typeof(SvgPathCommand), typeof(SvgGroupCommand), typeof(SvgFill), typeof(SvgStroke)],
            static type => Assert.All(type.GetProperties(), static property => Assert.False(property.SetMethod?.IsPublic ?? false, property.Name)));
    }
}
