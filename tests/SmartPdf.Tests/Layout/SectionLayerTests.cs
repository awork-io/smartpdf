using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class SectionLayerTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    private static Box Fill(Color color) => new([]) { Style = new BoxStyle { Background = color } };

    private static PdfDocument Document(BlockNode? background, BlockNode? foreground, params BlockNode[] content) =>
        Sections(new Section { Page = Page, Background = background, Foreground = foreground, Content = [.. content] });

    [Fact]
    [Spec("LAY-004/R1")]
    public void Layers_UseTheWholePageOnEveryPage()
    {
        var result = Clean(Document(
            Fill(Red), new Positioned(Lines("top", 1)) { X = Length.Pt(5), Y = Length.Pt(7) }, Lines("a", 12)));

        Assert.Equal(2, result.Layout.Pages.Count);
        for (var page = 0; page < 2; page++)
        {
            Assert.Equal(
                new LayoutRect { X = 0, Y = 0, Width = PageWidth, Height = PageHeight },
                result.Box(page, "/sections/0/background").Bounds);
            var positioned = result.Box(page, "/sections/0/foreground").Bounds;
            Assert.Equal((5.0, 7.0), (positioned.X, positioned.Y));
        }
    }

    [Fact]
    [Spec("LAY-004/R1")]
    public void Layers_AreAsWideAsThePageAndDoNotMoveTheContent()
    {
        var result = Clean(Document(Lines("back", 1), Lines("front", 1), Lines("a", 1)));

        var background = result.Box(0, "/sections/0/background").Bounds;
        Assert.Equal((0.0, 0.0, PageWidth), (background.X, background.Y, background.Width));
        Assert.Equal((0.0, 0.0), (result.Box(0, "/sections/0/foreground").Bounds.X, result.Box(0, "/sections/0/foreground").Bounds.Y));
        Assert.Equal(Margin, result.Box(0, Body(0)).Bounds.Y);
    }

    [Fact]
    [Spec("LAY-004/R1")]
    public void Layers_ArePaintedBehindAndInFrontAsArtifacts()
    {
        var result = Clean(Sections(new Section
        {
            Page = Page,
            Background = Fill(Red),
            Foreground = new Box([Lines("mark", 1)]) { Style = new BoxStyle { Background = Blue } },
            Header = Lines("head", 1),
            Footer = Lines("foot", 1),
            Content = [Lines("a", 1)],
        }));

        var content = LayerStreams.Page(result, 0);

        Assert.StartsWith("/Artifact BMC\n1 0 0 rg\n0 0 300 200 re\nf\nEMC\n", content, StringComparison.Ordinal);
        var blue = content.IndexOf("0 0 1 rg", StringComparison.Ordinal);
        Assert.True(blue > content.LastIndexOf("/P <<", StringComparison.Ordinal));
        Assert.True(content.IndexOf("/Artifact BMC", blue, StringComparison.Ordinal) > blue, "The text of the layer is an artifact.");
        Assert.DoesNotContain("BDC", content[blue..], StringComparison.Ordinal);
        Assert.Equal("P", PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-004/R1")]
    public void PageFields_InLayersShowTheirPage()
    {
        var result = Clean(Document(null, new Paragraph([new PageNumber(), "/", new PageCount()]), Lines("a", 12)));

        Assert.Equal("1/2", result.Box(0, "/sections/0/foreground").Text);
        Assert.Equal("2/2", result.Box(1, "/sections/0/foreground").Text);
    }

    [Fact]
    [Spec("LAY-004/R1")]
    public void LayerHigherThanThePage_IsReported()
    {
        var result = SmartPdfRenderer.Render(Document(Lines("back", 11), null, Lines("a", 1)), Options);

        Assert.Contains(("SPDF-LAY-001", "/sections/0/background"), result.Problems());
    }
}
