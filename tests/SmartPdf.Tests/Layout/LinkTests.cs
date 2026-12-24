using System.Text.RegularExpressions;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class LinkTests
{
    private static readonly NodeList<ConformanceProfile> Both = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1];

    [Fact]
    [Spec("LAY-002/R3")]
    public void Link_AddsAnAnnotationWithActionFlagsAndDescription()
    {
        var result = Render(new Paragraph(["See ", new Link("our site") { Uri = "https://example.com/a?b=(1)" }, "."]));

        var annotation = Assert.Single(PdfStructure.Annotations(result));
        Assert.Contains("/Subtype /Link", annotation, StringComparison.Ordinal);
        Assert.Contains("/F 4 ", annotation, StringComparison.Ordinal);
        Assert.Contains("/Border [0 0 0]", annotation, StringComparison.Ordinal);
        Assert.Contains("/A << /S /URI /URI (https://example.com/a?b=\\(1\\)) >>", annotation, StringComparison.Ordinal);
        Assert.Contains("/Contents (our site)", annotation, StringComparison.Ordinal);
        Assert.Matches(@"/StructParent \d+", annotation);
        var page = Assert.Single(PdfStructure.Pages(result));
        Assert.Matches(@"/Annots \[\d+ 0 R\]", page.Body);
        Assert.Contains("/Tabs /S", page.Body, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-002/R3")]
    public void Rectangle_CoversTheLinkText()
    {
        var result = Render(new Paragraph(["ab ", new Link("cd ") { Uri = "https://example.com" }, "ef"]));

        var rect = Rect(Assert.Single(PdfStructure.Annotations(result)));
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(result.Pdf.ToArray());
        var letters = pdf.GetPage(1).Letters;
        Assert.Equal(letters.First(static l => l.Value == "c").StartBaseLine.X, rect[0], 1);
        Assert.Equal(letters.First(static l => l.Value == "d").EndBaseLine.X, rect[2], 1);
        Assert.Equal(PageHeight - Margin - LineHeight, rect[1], 1);
        Assert.Equal(PageHeight - Margin, rect[3], 1);
    }

    [Fact]
    [Spec("LAY-002/R3")]
    public void WrappedLink_HasOneAnnotationPerLineAndOneElement()
    {
        var words = string.Join(' ', Enumerable.Repeat("link words", 15));

        var result = Render(new Paragraph([new Link(words) { Uri = "https://example.com", Alt = "The long link" }]));

        var annotations = PdfStructure.Annotations(result);
        Assert.Equal(result.Box(0, Body(0)).Text!.Split('\n').Length, annotations.Count);
        Assert.True(annotations.Count > 1);
        Assert.All(annotations, static a => Assert.Contains("/Contents (The long link)", a, StringComparison.Ordinal));
        Assert.Equal($"P(Link({string.Join(',', Enumerable.Repeat("*", annotations.Count))}))", PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-002/R3")]
    public void LinkWithStyledParts_IsOneAnnotationAndKeepsItsTags()
    {
        var result = Render(new Paragraph([new Link([new Strong("bold"), " plain"]) { Uri = "mailto:a@example.com" }]));

        var annotation = Assert.Single(PdfStructure.Annotations(result));
        Assert.Contains("/Contents (bold plain)", annotation, StringComparison.Ordinal);
        Assert.Equal("P(Link(Span,*))", PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-002/R3")]
    public void Links_AreBlueUnlessTheThemeOrRunSaysOtherwise()
    {
        var link = new Paragraph([new Link("x") { Uri = "tel:+4940123" }]);
        var themed = Doc(link) with { Theme = new Theme { Link = new TextStyle { Color = Color.Rgb(1, 2, 3) } } };

        var fragments = Paginator.Layout(Doc(link), Options, new DiagnosticBag());
        var other = Paginator.Layout(themed, Options, new DiagnosticBag());

        static Color Painted(DocumentFragment document) =>
            Assert.IsType<TextFragment>(document.Pages[0].Body[0]).Lines[0].Spans[0].Color;
        Assert.Equal(Color.Parse("#0B57D0"), Painted(fragments));
        Assert.Equal(Color.Rgb(1, 2, 3), Painted(other));
    }

    [Fact]
    [Spec("LAY-002/R3")]
    public void LinksInFooters_AreClickableOnEveryPageThroughOneElement()
    {
        var document = Sections(new Section
        {
            Page = Page,
            Footer = new Paragraph([new Link("example.com") { Uri = "https://example.com" }]),
            Content = [Lines("body", 10)],
        }) with
        {
            Conformance = Both,
        };

        var result = Clean(document);

        Assert.Equal(2, result.Layout.Pages.Count);
        Assert.Equal(2, PdfStructure.Annotations(result).Count);
        Assert.All(PdfStructure.Pages(result), static p => Assert.Contains("/Annots [", p.Body, StringComparison.Ordinal));
        Assert.Equal("P,P(Link(*,*))", PdfStructure.Tree(result));
    }

    [Fact]
    [Spec("LAY-002/R3")]
    public void LinksInRepeatedTableHeaders_BelongToTheFirstElement()
    {
        var table = new Table(
        [
            new TableRow([new TableCell([new Paragraph([new Link("site") { Uri = "https://example.com" }])])]),
            .. Enumerable.Range(1, 6).Select(static i => new TableRow([$"{i}"])),
        ])
        {
            HeaderRows = 1,
        };

        var result = Clean(Doc(table) with { Conformance = Both });

        Assert.Equal(2, PdfStructure.Annotations(result).Count);
        Assert.Contains("TH{Scope Column}(P(Link(*,*)))", PdfStructure.Tree(result), StringComparison.Ordinal);
    }

    [Theory]
    [Spec("LAY-002/R3")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/relative")]
    [InlineData("example.com")]
    [InlineData("")]
    public void OtherTargets_AreReportedAndPaintedAsText(string uri)
    {
        var result = SmartPdfRenderer.Render(Doc(new Paragraph([new Link("x") { Uri = uri }])), Options);

        Assert.Equal([("SPDF-LNK-001", Body(0) + "/inlines/0/uri")], result.Problems());
        Assert.Empty(PdfStructure.Annotations(result));
        Assert.Equal(["x"], result.Text(0));
    }

    [Fact]
    [Spec("LAY-002/R3")]
    public void LinkInsideALink_IsReportedAndTheOuterTargetWins()
    {
        var inner = new Link("in") { Uri = "https://example.com/inner" };

        var result = SmartPdfRenderer.Render(
            Doc(new Paragraph([new Link([inner]) { Uri = "https://example.com/outer" }])), Options);

        Assert.Equal([("SPDF-LNK-001", Body(0) + "/inlines/0/inlines/0")], result.Problems());
        Assert.Contains("/outer)", Assert.Single(PdfStructure.Annotations(result)), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-002/R3")]
    public void Targets_ArePercentEncodedAndALinkWithoutTextShowsItsTarget()
    {
        var result = Render(new Paragraph([new Link([]) { Uri = "https://example.com/ä b" }]));

        Assert.Contains("(https://example.com/%C3%A4%20b)", Assert.Single(PdfStructure.Annotations(result)), StringComparison.Ordinal);
        Assert.Equal(["https://example.com/ä b"], result.Text(0));
    }

    [Fact]
    [Spec("LAY-002/R3")]
    public void SpaceBeforeAWrap_GetsNoClickableArea()
    {
        var first = string.Join(' ', Enumerable.Repeat("mmmm", 5));

        var result = Render(new Paragraph([first, new Link(" mmmmmmmmmmmmmmmmmmmm") { Uri = "https://example.com" }]));

        var rect = Rect(Assert.Single(PdfStructure.Annotations(result)));
        Assert.True(rect[2] > rect[0]);
    }

    private static double[] Rect(string annotation) =>
        [.. Regex.Match(annotation, @"/Rect \[([^\]]*)\]").Groups[1].Value
            .Split(' ').Select(static n => double.Parse(n, System.Globalization.CultureInfo.InvariantCulture))];
}
