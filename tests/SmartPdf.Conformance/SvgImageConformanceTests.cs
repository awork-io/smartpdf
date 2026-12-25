using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>An SVG resource in <see cref="Image"/> blocks, rendered with no setup.</summary>
public sealed class SvgImageConformanceTests
{
    // One rendered pixel is one point.
    private const int Size = 200;

    // Left: a red to blue gradient. Right: solid teal. Along the top: a fading gradient and a translucent group, which
    // need a soft mask and a transparency group. 40 × 20 pt.
    private const string Logo = """
        <svg xmlns="http://www.w3.org/2000/svg" width="40pt" height="20pt" viewBox="0 0 40 20">
          <linearGradient id="g"><stop offset="0" stop-color="red"/><stop offset="1" stop-color="blue"/></linearGradient>
          <rect width="20" height="20" fill="url(#g)"/>
          <rect x="20" width="20" height="20" fill="teal"/>
          <linearGradient id="fade"><stop offset="0" stop-color="white"/><stop offset="1" stop-color="white" stop-opacity="0"/></linearGradient>
          <rect width="40" height="2" fill="url(#fade)"/>
          <g opacity="0.5"><rect width="4" height="2"/><rect x="2" width="4" height="2"/></g>
        </svg>
        """;

    [ValidatorFact("verapdf")]
    [Spec("SVG-001/R7")]
    public void DocumentWithSvgImages_PassesBothProfilesAndQpdf()
    {
        var pdf = Render(Document());

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("verapdf")]
    [Spec("SVG-001/R7")]
    public void DocumentWithSvgImages_PassesThePdf20Profiles()
    {
        var pdf = Render(Document() with { Conformance = [ConformanceProfile.PdfA4, ConformanceProfile.PdfUA2] });

        Assert.Empty(VeraPdf.Failures(pdf, "4"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua2"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("qpdf")]
    [Spec("SVG-001/R7")]
    public void DocumentWithSvgImages_PassesQpdf() => PdfValidators.AssertQpdfClean(Render(Document()));

    [ValidatorFact("mutool")]
    [Spec("SVG-001/R7")]
    public void SvgImages_PaintTheArtworkEverywhere()
    {
        var rendered = MuPdf.Render(Render(Document()));

        // The top left corner of each logo. Sampled: 3 pt and 17 pt into the gradient, and the middle of the teal half.
        foreach (var (name, x, y) in new (string, int, int)[]
        {
            ("background", 0, 0), ("content", 20, 40), ("table cell", 20, 70), ("layer", 20, 100), ("foreground", 160, 180),
        })
        {
            var middle = Size - 1 - (y + 10);
            var left = rendered.At(x + 3, middle);
            var right = rendered.At(x + 17, middle);
            var teal = rendered.At(x + 30, middle);
            Assert.True(left.Red > 180 && left.Blue < 75, $"{name}: {left}");
            Assert.True(right.Blue > 180 && right.Red < 75, $"{name}: {right}");
            Assert.True(teal.Red < 10 && Math.Abs(teal.Green - 128) < 4 && Math.Abs(teal.Blue - 128) < 4, $"{name}: {teal}");
        }
    }

    [Fact]
    [Spec("SVG-001/R7")]
    public void JsonDocument_GivesTheSameBytes()
    {
        var document = Document();
        var pdf = Render(document);

        var json = Pdf.RenderJson(SmartPdfJson.ToJson(document));

        Assert.Empty(json.Diagnostics);
        Assert.Equal(pdf.Bytes.ToArray(), json.Pdf.ToArray());
    }

    private static Core.Cos.CosRevision Render(PdfDocument document)
    {
        var result = Pdf.Render(document);
        Assert.Empty(result.Diagnostics);
        return result.Revision!;
    }

    // A 200 pt page with a 20 pt margin, so every logo has a known place.
    private static PdfDocument Document()
    {
        var logo = new Image("logo") { Alt = "Logo", Width = Length.Pt(40) };
        return new PdfDocument
        {
            Title = "Logo",
            Language = "en",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Resources = [new("logo", ResourceSource.Inline(Encoding.UTF8.GetBytes(Logo)))],
            Sections =
            [
                new Section
                {
                    Page = new PageSetup
                    {
                        Size = new PageSize { Width = Length.Pt(Size), Height = Length.Pt(Size) },
                        Margin = Edges.All(Length.Pt(20)),
                    },
                    Background = new Positioned(logo),
                    Foreground = new Positioned(logo) { X = 160, Y = 180 },
                    Content =
                    [
                        new Spacer(Length.Pt(20)),
                        logo,
                        new Spacer(Length.Pt(10)),
                        new Table([new TableRow([new TableCell([logo])])])
                        {
                            Style = new TableStyle { CellPadding = Edges.All(Length.Pt(0)) },
                        },
                        new Spacer(Length.Pt(10)),
                        new LayerStack(new Box([new Spacer(Length.Pt(20))])) { Foreground = [new Positioned(logo)] },
                    ],
                },
            ],
        };
    }
}
