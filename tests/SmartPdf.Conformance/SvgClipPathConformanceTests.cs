using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>SVG clip paths in a tagged figure: what is outside of them must not be painted.</summary>
public sealed class SvgClipPathConformanceTests
{
    // One SVG unit is one point and one pixel.
    private const int Size = 200;

    // One panel per way a clip path reaches the PDF. Every panel would be much larger without its clip path.
    private const string Artwork = """
        <svg xmlns="http://www.w3.org/2000/svg" width="200pt" height="200pt" viewBox="0 0 200 200">
          <defs>
            <clipPath id="circle"><circle cx="25" cy="25" r="20"/></clipPath>
            <clipPath id="ring" clip-rule="evenodd"><path d="M55 5h40v40h-40z M65 15h20v20h-20z"/></clipPath>
            <clipPath id="half" clipPathUnits="objectBoundingBox"><rect width="0.5" height="1"/></clipPath>
            <clipPath id="two"><rect x="5" y="55" width="30" height="30"/><polygon points="25,75 25,95 45,95 45,75"/></clipPath>
            <clipPath id="ellipse"><ellipse cx="75" cy="75" rx="20" ry="10" transform="rotate(90 75 75)"/></clipPath>
            <linearGradient id="fade"><stop offset="0" stop-color="red"/><stop offset="1" stop-color="red" stop-opacity="0.9"/></linearGradient>
          </defs>
          <rect width="50" height="50" fill="red" clip-path="url(#circle)"/>
          <rect x="50" width="50" height="50" fill="red" clip-path="url(#ring)"/>
          <rect x="105" y="5" width="80" height="40" fill="red" clip-path="url(#half)"/>
          <rect y="50" width="50" height="50" fill="red" clip-path="url(#two)"/>
          <rect x="50" y="50" width="50" height="50" fill="red" clip-path="url(#ellipse)"/>
          <g clip-path="url(#half)" opacity="0.5"><rect x="105" y="55" width="40" height="40"/><rect x="145" y="55" width="40" height="40"/></g>
          <rect y="105" width="90" height="40" fill="url(#fade)" clip-path="url(#half)"/>
          <g clip-path="url(#half)"><g clip-path="url(#half)"><rect x="100" y="105" width="80" height="40" fill="red"/></g></g>
        </svg>
        """;

    [ValidatorFact("verapdf")]
    [Spec("SVG-001/R8")]
    public void ClippedArtwork_PassesBothProfilesAndQpdf()
    {
        var pdf = Render(Artwork);

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("qpdf")]
    [Spec("SVG-001/R8")]
    public void ClippedArtwork_PassesQpdf() => PdfValidators.AssertQpdfClean(Render(Artwork));

    // PDF/A allows 28 nested graphics states; 60 nested clips must still pass.
    [ValidatorFact("verapdf")]
    [Spec("SVG-001/R8")]
    public void DeeplyNestedClips_PassPdfA()
    {
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 200 200\"><clipPath id=\"c\"><rect width=\"100\" height=\"100\"/></clipPath>"
            + string.Concat(Enumerable.Repeat("<g clip-path=\"url(#c)\"><rect width=\"200\" height=\"200\" fill=\"red\"/>", 60))
            + string.Concat(Enumerable.Repeat("</g>", 60)) + "</svg>";
        var pdf = Render(svg);

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("mutool")]
    [Spec("SVG-001/R8")]
    public void NothingIsPaintedOutsideTheClipPaths()
    {
        var rendered = MuPdf.Render(Render(Artwork));

        // Positions are SVG coordinates of pixels.
        var red = (255, 0, 0);
        var white = (255, 255, 255);
        var gray = (127, 127, 127);
        (string Name, int X, int Y, (int, int, int) Colour)[] samples =
        [
            ("inside the circle", 25, 25, red),
            ("corner outside the circle", 7, 7, white),
            ("on the ring", 60, 10, red),
            ("even-odd hole", 75, 25, white),
            ("left half of the box", 120, 25, red),
            ("right half of the box", 170, 25, white),
            ("first of two shapes", 10, 60, red),
            ("where both overlap", 30, 80, red),
            ("second of two shapes", 40, 90, red),
            ("outside both shapes", 40, 60, white),
            ("below the first shape", 10, 90, white),
            ("inside the turned ellipse", 75, 60, red),
            ("beside the turned ellipse", 60, 75, white),
            ("clipped translucent group", 120, 75, gray),
            ("outside the clipped group", 170, 75, white),
            ("clipped gradient", 20, 125, red),
            ("outside the clipped gradient", 70, 125, white),
            ("inside two nested clips", 110, 125, red),
            ("outside the nested clips", 150, 125, white),
        ];

        var wrong = samples
            .Select(sample => (sample, Actual: rendered.At(sample.X, Size - 1 - sample.Y)))
            .Where(static pair => Math.Abs(pair.Actual.Red - pair.sample.Colour.Item1) > 3
                || Math.Abs(pair.Actual.Green - pair.sample.Colour.Item2) > 30
                || Math.Abs(pair.Actual.Blue - pair.sample.Colour.Item3) > 30)
            .Select(static pair => $"{pair.sample.Name}: expected {pair.sample.Colour}, got {pair.Actual}");
        Assert.Empty(wrong);
    }

    // A page of exactly the size of the artwork, without margins.
    private static CosRevision Render(string svg)
    {
        var result = Pdf.Render(new PdfDocument
        {
            Title = "Clip paths",
            Language = "en",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Resources = [new("art", ResourceSource.Inline(Encoding.UTF8.GetBytes(svg)))],
            Sections =
            [
                new Section
                {
                    Page = new PageSetup
                    {
                        Size = new PageSize { Width = Length.Pt(Size), Height = Length.Pt(Size) },
                        Margin = Edges.All(Length.Pt(0)),
                    },
                    Content = [new Image("art") { Alt = "Shapes", Width = Length.Pt(Size) }],
                },
            ],
        });
        Assert.Empty(result.Diagnostics);
        return result.Revision!;
    }
}
