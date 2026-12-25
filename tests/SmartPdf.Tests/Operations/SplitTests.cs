using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Cos;
using Xunit;
using static SmartPdf.Tests.Operations.OperationDocuments;

namespace SmartPdf.Tests.Operations;

public sealed class SplitTests
{
    [Fact]
    [Spec("DOC-004/R2")]
    public void Split_GivesOneDocumentPerPage()
    {
        var result = PdfOperations.Split(Pages("One", "Two", "Three"));

        Assert.True(result.Succeeded);
        Assert.Equal("SPDF-OPS-004", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(["One", "Two", "Three"], result.Pages.Select(page => Assert.Single(Texts(Succeeded(page)))));
    }

    [Fact]
    [Spec("DOC-004/R2")]
    public void Split_CopiesOnlyWhatThePageUses()
    {
        var logo = ResourceSource.Inline(
            "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 4 4'><rect width='4' height='4' fill='#123456'/></svg>"u8.ToArray());
        var source = Pdf.Render(new PdfDocument
        {
            Title = "Mixed",
            Language = "en",
            Resources = [new("logo", logo)],
            Sections =
            [
                new Section
                {
                    Content =
                    [
                        new Image("logo") { Alt = "Logo", Width = 40 },
                        new Paragraph("Heavy") { Style = new TextStyle { Weight = FontWeight.Bold } },
                        new PageBreak(),
                        new Paragraph("Light"),
                    ],
                },
            ],
        });
        Assert.Empty(source.Diagnostics);

        var pages = PdfOperations.Split(source.Pdf).Pages;

        var first = CosText.Latin1(Succeeded(pages[0]));
        var second = CosText.Latin1(Succeeded(pages[1]));
        Assert.Contains("NotoSans-Bold", first, StringComparison.Ordinal);
        Assert.Contains("/Subtype /Form", first, StringComparison.Ordinal);
        Assert.DoesNotContain("NotoSans-Bold", second, StringComparison.Ordinal);
        Assert.DoesNotContain("/Subtype /Form", second, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-004/R2")]
    public void ExtractPages_ReordersAndRepeats()
    {
        var source = Render(
            new Paragraph([new Link("One") { Uri = "https://example.com/1" }]),
            new Paragraph("Two"),
            new Paragraph("Three"),
            new Paragraph("Four")).Pdf;

        var result = PdfOperations.ExtractPages(source, [4, 1, 2, 1]);

        var pdf = Succeeded(result);
        Assert.Equal(["Four", "One", "Two", "One"], Texts(pdf));
        var document = Open(pdf);

        // An annotation belongs to one page, so a repeated page gets its own.
        var copies = document.Pages.Where((_, i) => i is 1 or 3)
            .Select(page => Assert.IsType<CosArray>(document.Resolve(page.Dictionary["Annots"]))[0])
            .ToArray();
        Assert.NotEqual(copies[0], copies[1]);
    }

    [Fact]
    [Spec("DOC-004/R2")]
    public void ExtractPages_RemovesLinksAndBookmarksToPagesItLeftOut()
    {
        var result = PdfOperations.ExtractPages(HandWrittenPdfs.NamedDestinations(), [1, 2]);

        var pdf = Succeeded(result);
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-OPS-006", DiagnosticSeverity.Warning, "/pdf"), (warning.Code, warning.Severity, warning.Path));
        var document = Open(pdf);
        Assert.Equal(1, TargetPage(document, Dictionary(document, Assert.Single(Annotations(document, 0)), "A")["D"]));

        // "Three" loses its page but stays as the heading of its web link.
        Assert.Equal("One@1(Two@2),Three-(Web)", Outlines(document));
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(CosText.Latin1(pdf), "/Type /Page\\b"));
    }

    [Fact]
    [Spec("DOC-004/R2")]
    public void Split_DoesNotFollowReferencesIntoOtherPages()
    {
        // The second page has no /Type, and the first page refers to it outside any link.
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /MediaBox [0 0 9 9] >>");
        pdf.Add(3, "<< /Type /Page /Parent 2 0 R /PieceInfo << /Next 4 0 R >> >>");
        pdf.Add(4, "<< /Parent 2 0 R /Marker /Second >>");
        pdf.FinishTable();

        var first = Succeeded(PdfOperations.Split(pdf.ToArray()).Pages[0]);

        Assert.DoesNotContain("/Marker", CosText.Latin1(first), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-004/R2")]
    public void ExtractPages_ReportsPageNumbersOutsideTheDocument()
    {
        var result = PdfOperations.ExtractPages(Pages("One", "Two"), [1, 0, 3]);

        Assert.False(result.Succeeded);
        Assert.True(result.Pdf.IsEmpty);
        Assert.Equal(
            ["SPDF-OPS-003 /pageNumbers/1", "SPDF-OPS-003 /pageNumbers/2"],
            result.Diagnostics.Select(static d => $"{d.Code} {d.Path}"));
        Assert.Contains("1 to 2", result.Diagnostics[0].FixHint, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-004/R2")]
    public void ExtractPages_ReportsAnEmptySelection()
    {
        var result = PdfOperations.ExtractPages(Pages("One"), []);

        Assert.Equal("SPDF-OPS-002", Assert.Single(result.Diagnostics).Code);
        Assert.True(result.Pdf.IsEmpty);
    }

    [Fact]
    [Spec("DOC-004/R2")]
    public void SplitAndExtract_ReportUnreadableInput()
    {
        var split = PdfOperations.Split(CosText.Bytes("nothing"));
        var extract = PdfOperations.ExtractPages(ReadOnlyMemory<byte>.Empty, [1]);

        Assert.False(split.Succeeded);
        Assert.Empty(split.Pages);
        Assert.Equal("SPDF-OPS-001", Assert.Single(split.Diagnostics).Code);
        Assert.Equal("SPDF-OPS-001", Assert.Single(extract.Diagnostics).Code);
        Assert.Equal("/pdf", extract.Diagnostics[0].Path);
    }
}
