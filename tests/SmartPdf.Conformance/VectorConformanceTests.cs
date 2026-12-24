using SmartPdf.Core.Conformance;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Core.Text;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class VectorConformanceTests
{
    private const ConformanceProfile Both = ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1;

    private static readonly ContentColor Blue = ContentColor.Rgb(0.2, 0.4, 0.8);
    private static readonly ContentColor Red = ContentColor.Rgb(1, 0, 0);

    [ValidatorFact("verapdf")]
    [Spec("CNT-001/R4")]
    public void TaggedAndArtifactShapes_WithTransparency_PassBothProfilesAndQpdf()
    {
        var pdf = StyledReport();

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    // qpdf and veraPDF accept a page whose /ExtGState entries are missing; only rendering shows it.
    [ValidatorFact("mutool")]
    [Spec("CNT-001/R4")]
    public void TaggedReport_RendersItsTranslucentShapes()
    {
        // Half-transparent red over the card, which is 15 % blue over light gray.
        var (red, green, blue) = MuPdf.Render(StyledReport()).At(520, 775);

        Assert.InRange(red, 232, 238);
        Assert.InRange(green, 109, 115);
        Assert.InRange(blue, 116, 122);
    }

    [ValidatorFact("qpdf")]
    [Spec("CNT-001/R4")]
    public void RenderingSwatches_PassQpdf() => PdfValidators.AssertQpdfClean(Page(Swatches()));

    [ValidatorFact("verapdf")]
    [Spec("CNT-001/R4")]
    public void CmykShapes_FailPdfA()
    {
        var document = new DocumentBuilder { Title = "CMYK", Language = "en" };
        var page = document.AddPage(200, 200);
        page.BeginArtifact();
        page.Content.SetFillColor(ContentColor.Cmyk(1, 0, 0, 0));
        page.Content.DrawRectangle(10, 10, 50, 50, PathPaint.Fill);
        page.End();

        // Preflight does not check this yet (see CNT-001 "Integration").
        var failures = VeraPdf.Failures(ConformanceRenderer.Render(document, ConformanceProfile.PdfA2b).Pdf!, "2b");

        Assert.True(page.Content.UsesDeviceCmyk);
        Assert.NotEmpty(failures);
        Assert.All(failures, static rule => Assert.StartsWith("6.2.4.3/", rule, StringComparison.Ordinal));
    }

    [ValidatorFact("mutool")]
    [Spec("CNT-001/R5")]
    public void StyledShapes_RenderWithTheExpectedColours()
    {
        var rendered = MuPdf.Render(Page(Swatches()));

        (string Name, int X, int Y, (int R, int G, int B) Colour)[] samples =
        [
            ("card", 40, 120, (51, 102, 204)),
            ("card edge between corners", 100, 101, (51, 102, 204)),
            ("outside the rounded corner", 21, 101, (255, 255, 255)),
            ("hairline border, left", 10, 100, (0, 0, 0)),
            ("hairline border, top", 100, 190, (0, 0, 0)),
            ("inside the hairline border", 12, 100, (255, 255, 255)),
            ("divider dash", 21, 90, (255, 0, 0)),
            ("divider gap", 26, 90, (255, 255, 255)),
            ("translucent badge over white", 185, 120, (255, 128, 128)),
            ("translucent badge over the card", 160, 120, (153, 51, 102)),
            ("inside the clip", 40, 40, (0, 255, 0)),
            ("outside the clip", 70, 40, (255, 255, 255)),
            ("opaque again after restore", 90, 40, (51, 102, 204)),
            ("top border", 140, 68, (255, 0, 0)),
            ("left border", 112, 40, (51, 102, 204)),
            ("inside the borders", 140, 40, (255, 255, 255)),
            ("gray", 20, 75, (128, 128, 128)),
            ("cmyk cyan", 50, 75, (0, 255, 255)),
        ];

        var failures = samples
            .Select(sample => (sample, Actual: rendered.At(sample.X, sample.Y)))
            .Where(static pair => Math.Abs(pair.Actual.Red - pair.sample.Colour.R) > 3
                || Math.Abs(pair.Actual.Green - pair.sample.Colour.G) > 3
                || Math.Abs(pair.Actual.Blue - pair.sample.Colour.B) > 3)
            .Select(static pair => $"{pair.sample.Name}: expected {pair.sample.Colour}, got {pair.Actual}");

        Assert.Empty(failures);
    }

    // One 200 × 200 page. Line coordinates end in .5, so that a 1 point line covers whole pixels.
    private static ContentStreamBuilder Swatches()
    {
        var content = new ContentStreamBuilder();

        content.SetFillColor(Blue);
        content.DrawRoundedRectangle(20, 100, 160, 80, 16, PathPaint.Fill);

        content.SetLineWidth(1);
        content.DrawRoundedRectangle(10.5, 10.5, 180, 180, 12, PathPaint.Stroke);

        content.SaveState();
        content.SetStrokeColor(Red);
        content.SetDashPattern([5, 5]);
        content.DrawLine(20, 90.5, 180, 90.5);
        content.RestoreState();

        content.SaveState();
        content.SetFillColor(Red);
        content.SetOpacity(0.5, 1);
        content.DrawRoundedRectangle(150, 110, 45, 20, 10, PathPaint.Fill);
        content.RestoreState();

        content.SaveState();
        content.ClipRectangle(20, 20, 40, 40);
        content.SetFillColor(ContentColor.Rgb(0, 1, 0));
        content.DrawRectangle(0, 0, 200, 200, PathPaint.Fill);
        content.RestoreState();

        content.DrawRectangle(80, 30, 20, 20, PathPaint.Fill);

        content.DrawBorders(
            110, 20, 60, 50,
            top: new BorderSide(4, Red),
            right: new BorderSide(1, Blue),
            bottom: new BorderSide(1, Blue),
            left: new BorderSide(4, Blue));

        content.SetFillColor(ContentColor.Gray(0.5));
        content.DrawRectangle(15, 70, 15, 12, PathPaint.Fill);
        content.SetFillColor(ContentColor.Cmyk(1, 0, 0, 0));
        content.DrawRectangle(40, 70, 20, 12, PathPaint.Fill);

        return content;
    }

    // The smallest untagged document around one content stream.
    private static CosRevision Page(ContentStreamBuilder content)
    {
        var writer = new CosWriter();
        var catalog = writer.Reserve();
        var pages = writer.Reserve();
        var page = writer.WriteObject(new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = pages,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(200), new CosInteger(200) },
            ["Resources"] = new CosDictionary { ["ExtGState"] = content.GraphicsStates },
            ["Contents"] = writer.WriteObject(content.ToStream()),
        });
        writer.WriteObject(pages, new CosDictionary
        {
            ["Type"] = new CosName("Pages"),
            ["Kids"] = new CosArray { page },
            ["Count"] = new CosInteger(1),
        });
        writer.WriteObject(catalog, new CosDictionary { ["Type"] = new CosName("Catalog"), ["Pages"] = pages });

        return writer.Finish(new CosDictionary { ["Root"] = catalog });
    }

    // A tagged page with a card, a translucent badge as a figure, and text on top.
    private static CosRevision StyledReport()
    {
        var document = new DocumentBuilder { Title = "Vector shapes", Language = "en" };
        var page = document.AddPage(595, 842);
        var content = page.Content;

        page.BeginArtifact();
        content.SaveState();
        content.SetFillColor(ContentColor.Gray(0.96));
        content.SetStrokeColor(Blue);
        content.SetLineWidth(0.5);
        content.DrawRoundedRectangle(40, 640, 515, 160, 12, PathPaint.FillAndStroke);
        content.SetOpacity(0.15, 0.6);
        content.SetFillColor(Blue);
        content.DrawRoundedRectangle(40, 640, 515, 160, 12, PathPaint.FillAndStroke);
        content.SetOpacity(1, 1);
        content.SetDashPattern([3, 2]);
        content.SetLineCap(LineCapStyle.Round);
        content.SetLineJoin(LineJoinStyle.Round);
        content.DrawLine(56, 750, 539, 750);
        content.DrawBorders(40, 560, 515, 60, left: new BorderSide(4, Red), bottom: new BorderSide(0.5, default));
        content.ClipRectangle(40, 500, 100, 40);
        content.DrawRectangle(0, 0, 595, 842, PathPaint.Stroke);
        content.RestoreState();
        page.End();

        page.BeginElement(document.Structure.Add(StructureRole.Figure, "Status: overdue"));
        content.SaveState();
        content.SetOpacity(0.5, 1);
        content.SetFillColor(Red);
        content.DrawRoundedRectangle(450, 765, 80, 20, 10, PathPaint.Fill);
        content.RestoreState();
        page.End();

        page.BeginElement(document.Structure.Add(StructureRole.P));
        page.ShowText(new BasicTextShaper().Shape("Quarterly report", TestFonts.NotoSans), 18, 56, 766);
        page.End();

        var result = ConformanceRenderer.Render(document, Both);
        Assert.Empty(result.Diagnostics);
        return result.Pdf!;
    }
}
