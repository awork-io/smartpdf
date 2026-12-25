using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Fonts;
using SmartPdf.Svg;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.Svg;

/// <summary>SVG resources in <see cref="Image"/> blocks.</summary>
public sealed partial class SvgImageTests
{
    // 200 × 100 px, which is 150 × 75 pt.
    private const string Logo = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 100">
          <rect width="200" height="100" fill="#1e40af"/>
        </svg>
        """;

    private const string FirstImage = "/sections/0/content/0";

    [Theory]
    [InlineData(null, null, 150, 75)]
    [InlineData(100d, null, 100, 50)]
    [InlineData(null, 30d, 60, 30)]
    [InlineData(100d, 30d, 60, 30)]
    [InlineData(1000d, null, 500, 250)]
    [Spec("SVG-001/R7")]
    public void Image_IsSizedLikeARasterImage(double? width, double? height, double expectedWidth, double expectedHeight)
    {
        var image = new Image("logo")
        {
            Alt = "Logo",
            Width = width is { } w ? Length.Pt(w) : null,
            Height = height is { } h ? Length.Pt(h) : null,
        };

        var result = Pdf.Render(Document(Logo, new Section { Page = Square, Content = [image] }));

        Assert.Empty(result.Diagnostics);
        var bounds = Assert.Single(result.Layout.Pages[0].Boxes, static b => b.NodePath == FirstImage).Bounds;
        Assert.Equal((expectedWidth, expectedHeight), (bounds.Width, bounds.Height));

        // The form is 150 × 75 pt, so the page scales it to the box.
        var scale = (expectedWidth / 150).ToString("0.########", CultureInfo.InvariantCulture);
        Assert.Contains($"q\n{scale} 0 0 {scale} ", Content(result), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R7")]
    public void Image_IsAVectorFigureWithItsAlternativeText()
    {
        var result = Pdf.Render(Document(Logo, new Image("logo") { Alt = "Company logo" }));

        Assert.Empty(result.Diagnostics);
        var text = CosText.Latin1(result.Pdf);
        Assert.Contains("/Subtype /Form", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/Subtype /Image", text, StringComparison.Ordinal);
        Assert.Contains("/XObject << /Fm1 ", text, StringComparison.Ordinal);
        Assert.Contains("/Alt (Company logo)", text, StringComparison.Ordinal);
        Assert.Matches(@"/Figure << /MCID 0 >> BDC\nq\n1 0 0 1 [\d.]+ [\d.]+ cm\n/Fm1 Do\nQ\nEMC", Content(result));
    }

    [Fact]
    [Spec("SVG-001/R7")]
    public void DecorativeImage_IsAnArtifact()
    {
        var result = Pdf.Render(Document(Logo, new Image("logo") { Alt = AltText.Decorative }));

        Assert.Empty(result.Diagnostics);
        Assert.DoesNotContain("/Figure", CosText.Latin1(result.Pdf), StringComparison.Ordinal);
        Assert.Contains("/Artifact BMC\nq\n", Content(result), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R7")]
    public void EveryPlace_PaintsTheOneForm()
    {
        var image = new Image("logo") { Alt = "Logo", Width = Length.Pt(40) };
        var section = new Section
        {
            Page = Square,
            Background = new Positioned(image),
            Foreground = new Positioned(image) { Anchor = Anchor.BottomRight },
            Header = image,
            Content =
            [
                image,
                new Table([new TableRow([new TableCell([image]), "text"])]),
                new LayerStack(new Box([new Spacer(Length.Pt(40))])) { Foreground = [new Positioned(image)] },
                new Row([image, image]),
            ],
        };

        var result = Pdf.Render(Document(Logo, section));

        Assert.Empty(result.Diagnostics);
        var content = Content(result);
        Assert.Equal(8, Painting().Count(content));
        Assert.Single(Regex.Matches(CosText.Latin1(result.Pdf), "/Subtype /Form"));

        // Background, header and foreground are artifacts; the others are figures.
        Assert.Equal(5, Regex.Count(content, "/Figure <<"));
    }

    [Fact]
    [Spec("SVG-001/R7")]
    public void JsonAndCSharp_GiveTheSameBytes()
    {
        var document = Document(Logo, new Image("logo") { Alt = "Logo", Width = Length.Mm(30) });
        var json = SmartPdfJson.ToJson(document);

        var fromCode = document.Render();

        Assert.Empty(fromCode.Diagnostics);
        Assert.Equal(fromCode.Pdf.ToArray(), Pdf.RenderJson(json).Pdf.ToArray());
        Assert.Equal(fromCode.Pdf.ToArray(), document.Render().Pdf.ToArray());
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    [Spec("SVG-001/R7")]
    public void ByteOrderMarks_AreRead(string name)
    {
        var encoding = Encoding.GetEncoding(name);
        byte[] bytes = [.. encoding.GetPreamble(), .. encoding.GetBytes("\n  " + Logo)];
        var document = Document(Logo, new Image("logo") { Alt = "Logo" }) with { Resources = [new("logo", ResourceSource.Inline(bytes))] };

        var result = document.Render();

        Assert.Empty(result.Diagnostics);
        Assert.Contains("/Fm1 Do", Content(result), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R7")]
    public void DroppedParts_AreWarningsAtTheImage()
    {
        var svg = """<svg viewBox="0 0 10 10"><rect width="5" height="5"/><image href="a.png"/></svg>""";

        var result = Pdf.Render(Document(svg, new Image("logo") { Alt = "Logo" }));

        Assert.True(result.Succeeded);
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal(
            ("SPDF-SVG-010", DiagnosticSeverity.Warning, FirstImage + "/resourceName", "SVG-001/R2"),
            (warning.Code, warning.Severity, warning.Path, warning.RequirementId));
        Assert.StartsWith("Image 'logo' at /svg/image[1]: ", warning.Message, StringComparison.Ordinal);
        Assert.Contains("/Fm1 Do", Content(result), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<svg viewBox=\"0 0 10 10\">", "SPDF-SVG-001")]
    [InlineData("<html/>", "SPDF-SVG-002")]
    [InlineData("<svg width=\"0\" height=\"10\"/>", "SPDF-SVG-003")]
    [InlineData("GIF89a", "SPDF-IMG-003")]
    [Spec("SVG-001/R7")]
    public void UnusableData_IsOneErrorAtTheImage(string data, string code)
    {
        var result = Pdf.Render(Document(data, new Image("logo") { Alt = "Logo" }));

        Assert.False(result.Succeeded);
        var error = Assert.Single(result.Diagnostics);
        Assert.Equal((code, DiagnosticSeverity.Error, FirstImage + "/resourceName"), (error.Code, error.Severity, error.Path));
        Assert.DoesNotContain("/Subtype /Form", CosText.Latin1(result.Pdf), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R7")]
    public void Core_NeedsTheDecoder()
    {
        var document = Document(Logo, new Image("logo") { Alt = "Logo" });
        var options = new RenderOptions { DefaultFont = DefaultFonts.Regular };

        var without = SmartPdfRenderer.Render(document, options);
        var with = SmartPdfRenderer.Render(document, options.WithSvg());

        var error = Assert.Single(without.Diagnostics);
        Assert.Equal("SPDF-IMG-003", error.Code);
        Assert.Contains("VectorDecoder", error.FixHint, StringComparison.Ordinal);
        Assert.Empty(with.Diagnostics);
        Assert.Contains("/Fm1 Do", Content(with), StringComparison.Ordinal);
    }

    private static PageSetup Square { get; } = new()
    {
        Size = new PageSize { Width = Length.Pt(540), Height = Length.Pt(540) },
        Margin = Edges.All(Length.Pt(20)),
    };

    private static PdfDocument Document(string svg, params BlockNode[] content) =>
        Document(svg, new Section { Content = [.. content] });

    private static PdfDocument Document(string svg, Section section) => LayoutDocuments.Sections(section) with
    {
        Resources = [new("logo", ResourceSource.Inline(Encoding.UTF8.GetBytes(svg)))],
    };

    // The content stream of the first page.
    private static string Content(RenderResult result)
    {
        var page = PdfStructure.Pages(result)[0].Body;
        return Encoding.Latin1.GetString(PdfObjects.Stream(result.Revision!, PdfObjects.Reference(page, "Contents")));
    }

    [GeneratedRegex("/Fm1 Do")]
    private static partial Regex Painting();
}
