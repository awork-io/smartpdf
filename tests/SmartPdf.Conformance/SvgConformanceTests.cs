using System.Globalization;
using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Svg;
using SmartPdf.Tests;
using SmartPdf.Tests.Imaging;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class SvgConformanceTests
{
    private const ConformanceProfile Both = ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1;

    // Page and artwork are 200 × 200, so one SVG unit is one point and one pixel.
    private const int Size = 200;

    // A logo with every feature that reaches the PDF: curves, arcs, transforms, use, both fill rules, dashes,
    // strokes under a transform, translucent paint and a translucent group.
    private const string Logo = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 200">
          <defs><rect id="tile" width="40" height="40"/></defs>
          <rect x="10" y="10" width="90" height="70" rx="20" fill="#1e40af"/>
          <circle cx="150" cy="45" r="35" fill="#dc2626"/>
          <ellipse cx="125" cy="45" rx="25" ry="25" fill="#16a34a" fill-opacity="0.5"/>
          <path d="M20 150 A40 40 0 0 1 100 150 Z" fill="#f59e0b"/>
          <use href="#tile" x="-20" y="-20" transform="translate(150 140) rotate(45)" fill="#7c3aed"/>
          <path d="M10 180 H190" stroke="black" stroke-width="6" stroke-dasharray="20 10"/>
          <line y2="30" stroke="black" stroke-width="2" transform="translate(188 135) scale(4 1)"/>
          <g opacity="0.5"><rect x="110" y="90" width="20" height="20"/><rect x="120" y="90" width="20" height="20"/></g>
          <path d="M160 85h30v30h-30z M168 93h14v14h-14z" fill-rule="evenodd"/>
          <polygon points="10,90 40,90 25,108" fill="teal" stroke="black" stroke-width="2" stroke-linejoin="round" opacity="0.8"/>
        </svg>
        """;

    // One panel per way a gradient reaches the PDF. Positions are used by the pixel samples.
    private const string Gradients = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 200">
          <defs>
            <linearGradient id="across"><stop offset="0" stop-color="red"/><stop offset="1" stop-color="blue"/></linearGradient>
            <linearGradient id="steps" gradientUnits="userSpaceOnUse" x2="200">
              <stop offset="0" stop-color="black"/><stop offset="0.5" stop-color="white"/>
              <stop offset="0.5" stop-color="lime"/><stop offset="1" stop-color="black"/>
            </linearGradient>
            <radialGradient id="glow"><stop offset="0" stop-color="white"/><stop offset="1" stop-color="blue"/></radialGradient>
            <radialGradient id="lamp" href="#glow" fx="25%"/>
            <linearGradient id="fade"><stop offset="0" stop-color="black"/><stop offset="1" stop-color="black" stop-opacity="0"/></linearGradient>
            <linearGradient id="mirrored" href="#across" gradientUnits="userSpaceOnUse" x1="100" x2="125" spreadMethod="reflect"/>
            <linearGradient id="again" href="#mirrored" spreadMethod="repeat"/>
            <radialGradient id="rings" href="#across" gradientUnits="userSpaceOnUse" cx="15" cy="185" r="25" spreadMethod="reflect"/>
            <linearGradient id="turned" href="#across" gradientTransform="rotate(90 0.5 0.5)"/>
          </defs>
          <rect width="200" height="40" fill="url(#across)"/>
          <rect y="40" width="200" height="40" fill="url(#steps)"/>
          <circle cx="40" cy="125" r="40" fill="url(#glow)"/>
          <circle cx="175" cy="180" r="18" fill="url(#lamp)" stroke="black" stroke-width="4"/>
          <rect x="100" y="90" width="100" height="30" fill="url(#fade)"/>
          <rect x="100" y="125" width="50" height="30" fill="url(#mirrored)"/>
          <rect x="150" y="125" width="50" height="30" fill="url(#again)"/>
          <rect x="0" y="170" width="90" height="30" fill="url(#rings)"/>
          <path d="M100 160h30v30h-30z M108 168h14v14h-14z" fill="url(#turned)" fill-rule="evenodd"/>
          <g opacity="0.5"><rect x="135" y="160" width="10" height="30" fill="url(#turned)"/><rect x="140" y="160" width="10" height="30" fill="url(#fade)"/></g>
        </svg>
        """;

    [ValidatorFact("verapdf")]
    [Spec("SVG-001/R6")]
    public void FigureWithGradients_PassesBothProfilesAndQpdf()
    {
        var pdf = TaggedFigure(Parse(Gradients));

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("qpdf")]
    [Spec("SVG-001/R6")]
    public void PageWithGradients_PassesQpdf() => PdfValidators.AssertQpdfClean(Page(Parse(Gradients)));

    [ValidatorFact("mutool")]
    [Spec("SVG-001/R6")]
    public void Gradients_RenderTheirColourProgression()
    {
        var rendered = MuPdf.Render(Page(Parse(Gradients)));

        // Positions are SVG coordinates of pixels; the colour is that of the pixel's centre.
        Assert.Empty(Mismatches(rendered,
        [
            ("linear start", 10, 20, (242, 0, 13)),
            ("linear quarter", 50, 20, (190, 0, 65)),
            ("linear middle", 100, 20, (127, 0, 128)),
            ("linear end", 190, 20, (12, 0, 243)),
            ("first step", 50, 60, (129, 129, 129)),
            ("before the hard edge", 96, 60, (246, 246, 246)),
            ("after the hard edge", 103, 60, (0, 246, 0)),
            ("last step", 150, 60, (0, 126, 0)),
            ("radial centre", 40, 125, (252, 252, 255)),
            ("radial halfway", 60, 125, (124, 124, 255)),
            ("radial halfway up", 40, 105, (131, 131, 255)),
            ("radial edge", 78, 125, (9, 9, 255)),
            ("outside the circle", 5, 90, (255, 255, 255)),
            ("opaque end of the fade", 105, 105, (14, 14, 14)),
            ("middle of the fade", 150, 105, (129, 129, 129)),
            ("transparent end of the fade", 195, 105, (244, 244, 244)),
            ("reflect, first run", 112, 140, (127, 0, 128)),
            ("reflect, end of first run", 123, 140, (15, 0, 240)),
            ("reflect, on the way back", 137, 140, (127, 0, 128)),
            ("reflect, back at the start", 148, 140, (240, 0, 15)),
            ("repeat, end of a run", 173, 140, (15, 0, 240)),
            ("repeat, start of the next", 176, 140, (240, 0, 15)),
            ("turned gradient, top", 103, 161, (242, 0, 13)),
            ("turned gradient, bottom", 103, 188, (13, 0, 242)),
            ("even-odd hole", 115, 175, (255, 255, 255)),
        ], tolerance: 7));

        // MuPDF samples radial shadings up to a pixel off the centre, about 10 levels at this slope. Reflect and repeat
        // still differ by 250 at the turns.
        Assert.Empty(Mismatches(rendered,
        [
            ("ring centre", 15, 185, (248, 0, 7)),
            ("first ring outward", 27, 185, (127, 0, 128)),
            ("turn of the first ring", 40, 185, (5, 0, 250)),
            ("second ring coming back", 52, 185, (127, 0, 128)),
            ("turn of the second ring", 64, 185, (250, 0, 5)),
            ("third ring", 77, 185, (127, 0, 128)),
        ], tolerance: 12));
    }

    // The focus is left of the centre: the bright spot moves with it, and the outline is painted over the gradient.
    [ValidatorFact("mutool")]
    [Spec("SVG-001/R6")]
    public void Focus_MovesTheBrightSpotAndTheStrokeStaysOnTop()
    {
        var rendered = MuPdf.Render(TaggedFigure(Parse(Gradients)));

        var atFocus = rendered.At(166, Size - 1 - 180);
        var opposite = rendered.At(184, Size - 1 - 180);
        Assert.True(atFocus.Red > 220, atFocus.ToString());
        Assert.True(opposite.Red < 150, opposite.ToString());
        Assert.Equal((0, 0, 0), rendered.At(175, Size - 1 - 197));
    }

    // A group of 50 % over white can be no darker than half of its darkest paint.
    [ValidatorFact("mutool")]
    [Spec("SVG-001/R6")]
    public void GradientsInATranslucentGroup_AreTranslucentTogether()
    {
        var rendered = MuPdf.Render(Page(Parse(Gradients)));

        Assert.Empty(Mismatches(rendered, [("top of the group", 137, 161, (248, 127, 134))], tolerance: 7));
    }

    [ValidatorFact("verapdf")]
    [Spec("SVG-001/R3")]
    public void FigureWithAnSvgForm_PassesBothProfilesAndQpdf()
    {
        var pdf = TaggedFigure(Parse(Logo));

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("qpdf")]
    [Spec("SVG-001/R3")]
    public void PageWithAnSvgForm_PassesQpdf() => PdfValidators.AssertQpdfClean(Page(Parse(Logo)));

    // Validators do not notice a form that paints nothing; rendering the tagged file does.
    [ValidatorFact("mutool")]
    [Spec("SVG-001/R3")]
    public void TaggedFigure_PaintsTheArtwork()
    {
        var rendered = MuPdf.Render(TaggedFigure(Parse(Logo)));

        Assert.Empty(Mismatches(rendered, [("card", 55, 45, (30, 64, 175)), ("red circle", 170, 45, (220, 38, 38))]));
    }

    [ValidatorFact("mutool")]
    [Spec("SVG-001/R4")]
    public void Artwork_RendersWithCrispGeometryTheRightWayUp()
    {
        var rendered = MuPdf.Render(Page(Parse(Logo)));

        // Positions are SVG coordinates: x to the right, y down.
        Assert.Empty(Mismatches(rendered,
        [
            ("rounded card", 55, 45, (30, 64, 175)),
            ("card edge between corners", 55, 11, (30, 64, 175)),
            ("outside the rounded corner", 12, 12, (255, 255, 255)),
            ("red circle", 170, 45, (220, 38, 38)),
            ("outside the circle", 182, 18, (255, 255, 255)),
            ("translucent green over red", 130, 45, (121, 101, 56)),
            ("translucent green over white", 107, 45, (139, 209, 165)),
            ("inside the arc", 60, 130, (245, 158, 11)),
            ("outside the arc", 25, 115, (255, 255, 255)),
            ("below the arc's chord", 60, 165, (255, 255, 255)),
            ("tip of the rotated square", 150, 115, (124, 58, 237)),
            ("corner the square would have unrotated", 132, 122, (255, 255, 255)),
            ("dash", 20, 180, (0, 0, 0)),
            ("gap", 35, 180, (255, 255, 255)),
            ("above the 6 unit stroke", 20, 175, (255, 255, 255)),
            ("stroke widened by the scale", 185, 150, (0, 0, 0)),
            ("beside the widened stroke", 181, 150, (255, 255, 255)),
            ("group over white", 115, 100, (127, 127, 127)),
            ("group overlap is no darker", 125, 100, (127, 127, 127)),
            ("ring", 163, 100, (0, 0, 0)),
            ("even-odd hole", 175, 100, (255, 255, 255)),
            ("translucent polygon", 25, 96, (51, 153, 153)),
        ]));
    }

    [ValidatorFact("mutool")]
    [Spec("SVG-001/R4")]
    public void Path_IsFlippedOnce()
    {
        // A triangle in the top left corner of SVG space must end up at the top left of the page.
        var rendered = MuPdf.Render(Page(Parse("<svg viewBox=\"0 0 200 200\"><path d=\"M0 0H100L0 100Z\" fill=\"red\"/></svg>")));

        Assert.Equal((255, 0, 0), rendered.At(10, 190));
        Assert.Equal((255, 255, 255), rendered.At(10, 10));
    }

    private static SvgGraphic Parse(string svg)
    {
        Assert.True(SvgDocument.TryParse(svg, out var graphic));
        Assert.Empty(graphic.Diagnostics);
        return graphic;
    }

    private static List<string> Mismatches(
        MuPdf rendered, (string Name, int X, int Y, (int R, int G, int B) Colour)[] samples, int tolerance = 3) =>
    [
        .. samples
            .Select(sample => (sample, Actual: rendered.At(sample.X, Size - 1 - sample.Y)))
            .Where(pair => Math.Abs(pair.Actual.Red - pair.sample.Colour.R) > tolerance
                || Math.Abs(pair.Actual.Green - pair.sample.Colour.G) > tolerance
                || Math.Abs(pair.Actual.Blue - pair.sample.Colour.B) > tolerance)
            .Select(static pair => $"{pair.sample.Name}: expected {pair.sample.Colour}, got {pair.Actual}"),
    ];

    // Paints the form over the whole page.
    private static string Paint(SvgGraphic graphic) => string.Create(
        CultureInfo.InvariantCulture,
        $"q {Size / graphic.WidthInPoints:0.########} 0 0 {Size / graphic.HeightInPoints:0.########} 0 0 cm /Svg Do Q\n");

    // The smallest untagged document around the form.
    private static CosRevision Page(SvgGraphic graphic)
    {
        var writer = new CosWriter();
        var catalog = writer.Reserve();
        var pages = writer.Reserve();
        var page = writer.Reserve();
        var contents = writer.WriteObject(new CosStream(Encoding.ASCII.GetBytes(Paint(graphic))));
        var form = SvgPdfWriter.Write(writer, graphic);
        writer.WriteObject(page, new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = pages,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(Size), new CosInteger(Size) },
            ["Resources"] = new CosDictionary { ["XObject"] = new CosDictionary { ["Svg"] = form } },
            ["Contents"] = contents,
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

    // A PDF/A-2b and PDF/UA-1 page whose /Figure shows the artwork. The document builder cannot place a form yet, so
    // it draws a placeholder image, and an incremental update replaces that object with a form that paints the SVG.
    private static CosRevision TaggedFigure(SvgGraphic graphic)
    {
        var document = new DocumentBuilder { Title = "Logo", Language = "en" };
        var page = document.AddPage(Size, Size);
        page.BeginElement(document.Structure.Add(StructureRole.Figure, "Company logo"));
        page.DrawImage(TestImages.Png(TestPng.Encode(1, 1, TestPng.Gray, 8, static (_, _) => [0])), 0, 0, Size, Size);
        page.End();
        var result = ConformanceRenderer.Render(document, Both);
        Assert.Empty(result.Diagnostics);

        // Without fonts the objects are catalog, page tree, page and then the image.
        var placeholder = new CosIndirectReference(4);
        Assert.Contains("\n4 0 obj\n<< /Type /XObject /Subtype /Image", Encoding.Latin1.GetString(result.Pdf!.Bytes.Span), StringComparison.Ordinal);

        var writer = CosWriter.CreateIncrementalUpdate(result.Pdf!);
        var svg = SvgPdfWriter.Write(writer, graphic);

        // An image covers the unit square, so the replacement does too.
        var wrapper = new CosStream("/Svg Do\n"u8.ToArray());
        wrapper.Dictionary["Type"] = new CosName("XObject");
        wrapper.Dictionary["Subtype"] = new CosName("Form");
        wrapper.Dictionary["BBox"] = new CosArray
        {
            new CosInteger(0), new CosInteger(0), new CosReal(graphic.WidthInPoints), new CosReal(graphic.HeightInPoints),
        };
        wrapper.Dictionary["Matrix"] = new CosArray
        {
            new CosReal(1 / graphic.WidthInPoints), new CosInteger(0), new CosInteger(0), new CosReal(1 / graphic.HeightInPoints),
            new CosInteger(0), new CosInteger(0),
        };
        wrapper.Dictionary["Resources"] = new CosDictionary { ["XObject"] = new CosDictionary { ["Svg"] = svg } };
        writer.WriteObject(placeholder, wrapper);
        return writer.Finish();
    }
}
