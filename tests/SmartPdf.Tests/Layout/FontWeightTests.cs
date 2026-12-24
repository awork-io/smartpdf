using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Fonts;
using Xunit;
using static SmartPdf.Tests.Layout.LayoutDocuments;

namespace SmartPdf.Tests.Layout;

public sealed class FontWeightTests
{
    private const string Regular = "NotoSans-Regular";
    private const string Bold = "NotoSans-Bold";

    private static readonly TextStyle BoldStyle = new() { Weight = FontWeight.Bold };

    private static readonly RenderOptions BothFonts = Options with { DefaultBoldFont = TestFonts.Parse(TestFonts.Bytes("NotoSans-Bold.ttf")) };

    [Fact]
    [Spec("LAY-001/R2")]
    public void Bold_FromANodeANamedStyleATheme_UsesTheBoldDefaultFont()
    {
        var document = Doc(
            new Paragraph("style") { Style = BoldStyle },
            new Paragraph("named") { StyleName = "strongly" },
            new Paragraph([new TextRun("run") { Style = BoldStyle }]),
            new Paragraph("plain")) with
        {
            Theme = new Theme { Styles = [new("strongly", BoldStyle)] },
        };

        Assert.Equal([Bold, Bold, Bold, Regular], Fonts(document));

        var themed = Doc(new Paragraph("themed")) with { Theme = new Theme { Paragraph = BoldStyle } };
        Assert.Equal([Bold], Fonts(themed));
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void Normal_TurnsOffTheBoldOfHeadingsAndStrongText()
    {
        var normal = new TextStyle { Weight = FontWeight.Normal };
        var document = Doc(
            new Heading(1, "heading"),
            new Heading(1, "light") { Style = normal },
            new Paragraph([new Strong("strong")]));

        Assert.Equal([Bold, Regular, Bold], Fonts(document));
        Assert.Equal([Bold, Regular, Regular], Fonts(document with { Theme = new Theme { Strong = normal } }));
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void Bold_InATableHeaderStyle_UsesTheBoldDefaultFont()
    {
        var table = new Table([new TableRow(["head"]), new TableRow(["cell"])])
        {
            HeaderRows = 1,
            Style = new TableStyle { HeaderText = BoldStyle },
        };

        Assert.Equal([Bold, Regular], Fonts(Doc(table)));
    }

    [Fact]
    [Spec("LAY-001/R2")]
    public void FontFamily_NamesTheFaceWhateverTheWeight()
    {
        var document = Doc(new Paragraph("text") { Style = BoldStyle with { FontFamily = "body" } }) with
        {
            Resources = [new("body", ResourceSource.Inline(TestFonts.Bytes("NotoSans-Regular.ttf")))],
        };

        Assert.Equal([Regular], Fonts(document));
    }

    private static string[] Fonts(PdfDocument document)
    {
        var result = SmartPdfRenderer.Render(document, BothFonts);
        Assert.Empty(result.Diagnostics);
        return [.. result.Layout.Pages.SelectMany(static p => p.Boxes).Where(static b => b.Font is not null).Select(static b => b.Font!.PostScriptName)];
    }
}
