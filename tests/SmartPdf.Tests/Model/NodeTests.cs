using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;
using Xunit;

namespace SmartPdf.Tests.Model;

public sealed class NodeTests
{
    [Fact]
    [Spec("API-001/R2")]
    public void Strings_ConvertToTextRunsInsideCollections()
    {
        var footer = new Paragraph(["Page ", new PageNumber(), " of ", new PageCount()]);

        Assert.Equal(4, footer.Inlines.Count);
        Assert.Equal(new TextRun("Page "), footer.Inlines[0]);
        Assert.IsType<PageCount>(footer.Inlines[3]);
    }

    [Fact]
    [Spec("API-001/R2")]
    public void TextNodes_AcceptPlainStrings()
    {
        Assert.Equal(new Paragraph([new TextRun("Hello")]), new Paragraph("Hello"));
        Assert.Equal(new Strong([new TextRun("Hello")]), new Strong("Hello"));
        Assert.Equal(new Emphasis([new TextRun("Hello")]), new Emphasis("Hello"));
        Assert.Equal(new Heading(2, [new TextRun("Hello")]), new Heading(2, "Hello"));
    }

    [Fact]
    [Spec("API-001/R2")]
    public void Document_ExpressesSectionsAndPaginationHints()
    {
        var document = new PdfDocument
        {
            Title = "Invoice",
            Language = "en-US",
            Conformance = [ConformanceProfile.PdfUA1],
            Sections =
            [
                new Section
                {
                    Footer = new Paragraph("footer"),
                    Content =
                    [
                        new Heading(1, "Invoice") { KeepWithNext = true },
                        new Image("logo") { Alt = "Company logo", Width = Length.Mm(40) },
                        new Divider { BreakBefore = true },
                    ],
                },
            ],
        };

        var content = document.Sections[0].Content;
        Assert.True(content[0].KeepWithNext);
        Assert.Equal("Company logo", Assert.IsType<Image>(content[1]).Alt.Text);
        Assert.True(content[2].BreakBefore);
        Assert.Null(document.Sections[0].Header);
    }

    [Fact]
    [Spec("API-001/R2")]
    public void AltText_MarksDecorativeImagesExplicitly()
    {
        Assert.True(AltText.Decorative.IsDecorative);
        Assert.Null(AltText.Decorative.Text);
        Assert.False(((AltText)string.Empty).IsDecorative);
        Assert.NotEqual(AltText.Decorative, (AltText)string.Empty);
    }
}
