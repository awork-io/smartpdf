using SmartPdf.Core.Document;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Fonts;

namespace SmartPdf.Tests.Conformance;

/// <summary>A small accessible report: heading, paragraphs, a Unicode line and two pagination artifacts.</summary>
internal static class SampleReport
{
    internal const string Title = "Jahresbericht 2026";
    internal const string Heading = "Jahresbericht 2026 — Übersicht";
    internal const string Paragraph = "Hello, SmartPdf! Café — 1,440.00 €";
    internal const string Unicode = "Mono \U0001D670\U0001D671\U0001D672 \U0001D55A Zürich";

    // U+002F and U+2215 share a glyph in Noto Sans, which forces an /ActualText span inside the paragraph.
    internal const string SharedGlyph = "Ratio 1/2 and 1\u22152";
    internal const string Footer = "Seite 1";

    internal static DocumentBuilder Create()
    {
        var document = new DocumentBuilder
        {
            Title = Title,
            Language = "de-DE",
            Author = "Ada Lovelace",
            CreatorTool = "SmartPdf tests",
            Created = new DateTimeOffset(2026, 1, 31, 9, 30, 0, TimeSpan.FromHours(1)),
            Modified = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero),
        };
        var page = document.AddPage(595, 842);

        page.BeginArtifact();
        page.FillRectangle(56, 800, 483, 1);
        page.End();

        var heading = document.Structure.Add(StructureRole.H1);
        page.BeginElement(heading);
        Show(page, Heading, TestFonts.NotoSans, 20, 760);
        page.End();

        var paragraph = document.Structure.Add(StructureRole.P);
        page.BeginElement(paragraph);
        Show(page, Paragraph, TestFonts.NotoSans, 12, 720);
        Show(page, SharedGlyph, TestFonts.NotoSans, 12, 700);
        page.End();

        var span = paragraph.Add(StructureRole.Span);
        page.BeginElement(span);
        Show(page, Unicode, TestFonts.DejaVuSansMono, 12, 680);
        page.End();

        page.BeginArtifact();
        Show(page, Footer, TestFonts.NotoSans, 9, 40);
        page.End();

        return document;
    }

    internal static void Show(DocumentPage page, string text, TrueTypeFont font, double size, double y) =>
        page.ShowText(new BasicTextShaper().Shape(text, font), size, 56, y);
}
