using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Layout;

/// <summary>Small documents with round numbers: a 300 x 200 pt page with 20 pt margins and 10 pt text on 20 pt lines.</summary>
internal static class LayoutDocuments
{
    internal const double PageWidth = 300;
    internal const double PageHeight = 200;
    internal const double Margin = 20;
    internal const double ContentWidth = 260;
    internal const double LineHeight = 20;

    internal static RenderOptions Options { get; } = new() { DefaultFont = TestFonts.NotoSans };

    internal static PageSetup Page { get; } = new()
    {
        Size = new PageSize { Width = Length.Pt(PageWidth), Height = Length.Pt(PageHeight) },
        Margin = Edges.All(Length.Pt(Margin)),
    };

    internal static PdfDocument Doc(params BlockNode[] content) => Sections(new Section { Page = Page, Content = [.. content] });

    internal static PdfDocument Sections(params Section[] sections) => new()
    {
        Title = "Layout",
        Language = "en",
        Theme = new Theme { Text = new TextStyle { FontSize = Length.Pt(10), LineHeight = 2 } },
        Sections = [.. sections],
    };

    /// <summary>A paragraph of exactly <paramref name="count"/> lines of 20 pt.</summary>
    internal static Paragraph Lines(string name, int count) =>
        new(string.Join('\n', Enumerable.Range(1, count).Select(i => $"{name} {i}")));

    internal static RenderResult Render(params BlockNode[] content) => SmartPdfRenderer.Render(Doc(content), Options);

    internal static RenderResult Clean(PdfDocument document)
    {
        var result = SmartPdfRenderer.Render(document, Options);
        Assert.Empty(result.Diagnostics);
        return result;
    }

    internal static RenderResult Clean(params BlockNode[] content) => Clean(Doc(content));

    internal static LayoutBox Box(this RenderResult result, int page, string path) =>
        Assert.Single(result.Layout.Pages[page].Boxes, b => b.NodePath == path);

    internal static string Body(int index) => $"/sections/0/content/{index}";

    internal static string[] Text(this RenderResult result, int page) =>
        [.. result.Layout.Pages[page].Boxes.Where(static b => b.Text is not null).SelectMany(static b => b.Text!.Split('\n'))];

    internal static (string Code, string Path)[] Problems(this RenderResult result) =>
        [.. result.Diagnostics.Select(static d => (d.Code, d.Path))];

    internal static bool HasErrors(this RenderResult result) =>
        result.Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error);
}
