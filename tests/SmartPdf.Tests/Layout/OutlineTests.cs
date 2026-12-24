using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class OutlineTests
{
    [Fact]
    [Spec("LAY-002/R4")]
    public void Headings_BecomeNestedItemsAtTheirPositions()
    {
        var result = Clean(
            new Heading(1, "One"),
            new Heading(2, "Two"),
            new Heading(3, "Three"),
            new Heading(2, "Four") { BreakBefore = true },
            new Heading(1, "Five"));

        // Headings of 24, 18 and 14 pt on lines of twice the size; the page is 200 pt high with a 20 pt margin.
        Assert.Equal("One@1 20 180(Two@1 20 132(Three@1 20 96),Four@2 20 180),Five@2 20 144", PdfStructure.Outlines(result));
    }

    [Fact]
    [Spec("LAY-002/R4")]
    public void SkippedLevels_NestUnderTheNearestLowerLevel()
    {
        var result = Clean(new Heading(1, "A"), new Heading(3, "B"), new Heading(2, "C"));

        Assert.Matches(@"^A@1 [\d ]+\(B@1 [\d ]+,C@1 [\d ]+\)$", PdfStructure.Outlines(result));
    }

    [Fact]
    [Spec("LAY-002/R4")]
    public void HeadingsInContainersAreListedAndHeadersAndFootersAreNot()
    {
        var document = Sections(new Section
        {
            Page = Page,
            Header = new Heading(1, "Header"),
            Footer = new Heading(1, "Footer"),
            Content = [new Box([new Heading(1, [new Strong("In"), " a box"])])],
        });

        Assert.Matches(@"^In a box@1 [\d ]+$", PdfStructure.Outlines(Clean(document)));
    }

    [Fact]
    [Spec("LAY-002/R4")]
    public void DocumentWithoutHeadings_HasNoOutlines()
    {
        Assert.Equal(string.Empty, PdfStructure.Outlines(Clean(new Paragraph("x"))));
    }
}
