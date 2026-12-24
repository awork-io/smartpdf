using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Fonts;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class InternalLinkTests
{
    [Fact]
    [Spec("LAY-003/R3")]
    public void TargetId_AddsAGoToAnnotationToThePageAndPositionOfTheBlock()
    {
        var result = Clean(Go("end"), Lines("fill", 3), new Heading(1, "End") { Id = "end", BreakBefore = true });

        var annotation = Assert.Single(PdfStructure.Annotations(result));
        var page = PdfStructure.Pages(result)[1].Number;
        Assert.Contains($"/A << /S /GoTo /D [{page} 0 R /XYZ 20 180 null] >>", annotation, StringComparison.Ordinal);
        Assert.Contains("/Contents (go)", annotation, StringComparison.Ordinal);
        Assert.Contains("/F 4", annotation, StringComparison.Ordinal);
        Assert.Contains("P(Link(*))", PdfStructure.Tree(result), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void SplitAndContainerBlocks_AreReachedAtTheirFirstPart()
    {
        var result = Clean(
            new Paragraph([new Link("long") { TargetId = "long" }, " ", new Link("box") { TargetId = "box" }]),
            Lines("long", 12) with { Id = "long" },
            new Column([new Table([new TableRow(["x"])]) { Id = "table" }]) { Id = "box" },
            new Paragraph([new Link("table") { TargetId = "table" }]));

        var annotations = PdfStructure.Annotations(result);
        var pages = PdfStructure.Pages(result);
        var table = result.Box(1, Body(2)).Bounds.Y;
        Assert.Equal(3, annotations.Count);
        Assert.Contains($"/D [{pages[0].Number} 0 R /XYZ 20 160 null]", annotations[0], StringComparison.Ordinal);
        var there = string.Create(CultureInfo.InvariantCulture, $"/D [{pages[1].Number} 0 R /XYZ 20 {PageHeight - table} null]");
        Assert.Contains(there, annotations[1], StringComparison.Ordinal);
        Assert.Contains(there, annotations[2], StringComparison.Ordinal);
    }

    [Theory]
    [Spec("LAY-003/R3")]
    [InlineData(ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1, false)]
    [InlineData(ConformanceProfile.PdfA4 | ConformanceProfile.PdfUA2, true)]
    public void InternalLinks_NameTheStructureElementInPdf20(ConformanceProfile profile, bool structureDestination)
    {
        var profiles = Enum.GetValues<ConformanceProfile>().Where(p => p != ConformanceProfile.None && profile.HasFlag(p));
        var document = Doc(Go("end"), new Heading(1, "End") { Id = "end" }) with { Conformance = [.. profiles] };

        var result = Clean(document);

        var annotation = Assert.Single(PdfStructure.Annotations(result));
        var destination = Regex.Match(annotation, @"/SD \[(\d+) 0 R /XYZ 20 160 null\]");
        Assert.Equal(structureDestination, destination.Success);
        if (destination.Success)
        {
            var element = PdfObjects.Dictionary(
                new CosRevision(result.Pdf, 0, 0, [], []), int.Parse(destination.Groups[1].Value, CultureInfo.InvariantCulture));
            Assert.Contains("/S /H1 ", element, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void TargetsThatCannotBeUsed_AreReportedAndPaintedAsText()
    {
        var result = SmartPdfRenderer.Render(
            Doc(new Paragraph(
            [
                new Link("a") { TargetId = "missing" },
                new Link("b") { TargetId = "here", Uri = "https://example.com" },
                new Link("c"),
            ])
            { Id = "here" }),
            Options);

        Assert.Equal(
            [
                ("SPDF-LNK-002", Body(0) + "/inlines/0/targetId"),
                ("SPDF-LNK-001", Body(0) + "/inlines/1"),
                ("SPDF-LNK-001", Body(0) + "/inlines/2"),
            ],
            result.Problems());
        Assert.Empty(PdfStructure.Annotations(result));
        Assert.Equal(["abc"], result.Text(0));
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void DuplicateIds_AreReportedAndTheFirstKeepsThem()
    {
        var result = SmartPdfRenderer.Render(
            Doc(Go("twice"), new Paragraph("one") { Id = "twice" }, new Box([new Paragraph("two") { Id = "twice" }])), Options);

        Assert.Equal([("SPDF-LNK-002", Body(2) + "/children/0/id")], result.Problems());
        Assert.Contains("/XYZ 20 160 null", Assert.Single(PdfStructure.Annotations(result)), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void BlocksInPageHeaders_CannotBeTargets()
    {
        var document = Sections(new Section { Page = Page, Header = new Paragraph("top") { Id = "top" }, Content = [Go("top")] });

        var result = SmartPdfRenderer.Render(document, Options);

        Assert.Equal([("SPDF-LNK-002", Body(0) + "/inlines/0/targetId")], result.Problems());
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void TargetThatPaintsNothing_IsReportedWithoutAnAnnotation()
    {
        var result = SmartPdfRenderer.Render(Doc(Go("empty"), new Table([]) { Id = "empty" }), Options);

        Assert.Equal([("SPDF-LNK-002", Body(0) + "/inlines/0/targetId")], result.Problems());
        Assert.Empty(PdfStructure.Annotations(result));
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void InternalLinksInPageHeaders_AreClickableOnEveryPage()
    {
        var document = Sections(new Section
        {
            Page = Page,
            Header = Go("start"),
            Content = [Lines("first", 1) with { Id = "start" }, Lines("more", 12)],
        });

        var result = Clean(document);

        Assert.Equal(result.Layout.Pages.Count, PdfStructure.Annotations(result).Count);
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void TargetInARepeatedFooter_IsItsTaggedCopy()
    {
        var table = new Table(
        [
            .. Enumerable.Range(1, 8).Select(static i => new TableRow([$"Row {i}"])),
            new TableRow([new TableCell([new Paragraph("total") { Id = "total" }])]),
        ])
        {
            FooterRows = 1,
            RepeatFooterRows = true,
        };

        var result = Clean(Go("total"), table);

        var last = PdfStructure.Pages(result)[^1].Number;
        Assert.True(result.Layout.Pages.Count > 1);
        Assert.Contains($"/D [{last} 0 R /XYZ ", Assert.Single(PdfStructure.Annotations(result)), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void Underline_DrawsALineBelowTheTextAsAnArtifact()
    {
        var document = Doc(new Paragraph(["ab ", new Link("cd ") { Uri = "https://example.com" }, "ef"]));
        document = document with { Theme = document.Theme! with { Link = new TextStyle { Underline = true } } };

        var result = Clean(document);

        var link = Assert.Single(PdfStructure.Annotations(result));
        var rectangle = Regex.Match(link, @"/Rect \[([\d.]+) [\d.]+ ([\d.]+)");
        var line = Assert.Single(Fills(result));
        var font = TestFonts.NotoSans;
        var scale = 10.0 / font.UnitsPerEm;
        var baseline = Baseline(result);
        Assert.Equal(double.Parse(rectangle.Groups[1].Value, CultureInfo.InvariantCulture), line.X, 3);
        Assert.Equal(double.Parse(rectangle.Groups[2].Value, CultureInfo.InvariantCulture), line.X + line.Width, 3);
        Assert.Equal(font.UnderlineThickness * scale, line.Height, 3);
        Assert.Equal(baseline + (font.UnderlinePosition * scale), line.Y + line.Height, 3);
        Assert.True(font.UnderlinePosition < 0 && font.UnderlineThickness > 0);
        Assert.Matches(@"/Artifact BMC\n(.*\n){0,3}[\d. ]+ re\n", Content(result));
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void Underline_IsOneLineAcrossSpansOfOneStyle()
    {
        var style = new TextStyle { Underline = true };

        var result = Clean(new Paragraph(["one ", new Strong("two"), " three "]) { Style = style });

        // The bold word has its own font, so its line can differ in thickness, but none has a gap.
        var lines = Fills(result).OrderBy(static l => l.X).ToArray();
        Assert.Equal(20, lines[0].X, 3);
        Assert.All(lines.Zip(lines.Skip(1)), static pair => Assert.Equal(pair.First.X + pair.First.Width, pair.Second.X, 3));
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void Text_IsNotUnderlinedUnlessAStyleSaysSo()
    {
        var result = Clean(new Paragraph(["a ", new Link("b") { Uri = "https://example.com" }]));

        Assert.Empty(Fills(result));
    }

    [Fact]
    [Spec("LAY-003/R3")]
    public void Emphasis_UsesTheItalicDefaultFont()
    {
        var options = Options with { DefaultItalicFont = TestFonts.DejaVuSansMono };
        var content = new BlockNode[]
        {
            new Paragraph([new Emphasis("italic")]),
            new Paragraph("styled") { Style = new TextStyle { FontStyle = FontStyle.Italic } },
            new Paragraph([new Emphasis("upright")]) { Style = new TextStyle { Weight = FontWeight.Bold } },
            new Paragraph([new Emphasis([new TextRun("normal") { Style = new TextStyle { FontStyle = FontStyle.Normal } }])]),
        };

        var result = SmartPdfRenderer.Render(Doc(content), options);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            [TestFonts.DejaVuSansMono.PostScriptName, TestFonts.DejaVuSansMono.PostScriptName, TestFonts.NotoSans.PostScriptName, TestFonts.NotoSans.PostScriptName],
            Enumerable.Range(0, 4).Select(i => result.Box(0, Body(i)).Font!.PostScriptName));
    }

    private static Paragraph Go(string target) => new([new Link("go") { TargetId = target }]);

    private static string Content(RenderResult result)
    {
        var revision = new CosRevision(result.Pdf, 0, 0, [], []);
        var page = PdfStructure.Pages(result)[0].Body;
        return CosText.Latin1(PdfObjects.Stream(revision, PdfObjects.Reference(page, "Contents")));
    }

    private static IReadOnlyList<LayoutRect> Fills(RenderResult result) =>
        [.. Regex.Matches(Content(result), @"([\d.]+) ([\d.]+) ([\d.]+) ([\d.]+) re\nf")
            .Select(static m => new LayoutRect { X = Value(m, 1), Y = Value(m, 2), Width = Value(m, 3), Height = Value(m, 4) })];

    private static double Baseline(RenderResult result)
    {
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(result.Pdf.ToArray());
        return pdf.GetPage(1).Letters[0].StartBaseLine.Y;
    }

    private static double Value(Match match, int group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
}
