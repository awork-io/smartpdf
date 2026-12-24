using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Core.Imaging;
using SmartPdf.Tests;
using SmartPdf.Tests.Imaging;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class ImageConformanceTests
{
    private const ConformanceProfile Both = ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1;

    [ValidatorFact("qpdf")]
    [Spec("IMG-001/R3")]
    public void EveryKindOfImage_PassesQpdf() => PdfValidators.AssertQpdfClean(Render(Gallery(), ConformanceProfile.None));

    [ValidatorFact("verapdf")]
    [Spec("IMG-001/R4")]
    public void FiguresWithImages_PassBothProfilesAndQpdf()
    {
        var pdf = Render(Gallery(), Both);

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("verapdf")]
    [Spec("IMG-001/R4")]
    public void CmykWithoutAProfile_FailsVeraPdfAndPreflight()
    {
        var document = Gallery(Jpeg(4, [0, 0, 0, 0], adobeTransform: 0));

        var unchecked2b = ConformanceRenderer.Render(document, ConformanceProfile.PdfA2b, preflight: false);
        var checked2b = ConformanceRenderer.Render(document, ConformanceProfile.PdfA2b);

        Assert.All(VeraPdf.Failures(unchecked2b.Pdf!, "2b"), static rule => Assert.StartsWith("6.2.4.3/", rule, StringComparison.Ordinal));
        Assert.NotEmpty(VeraPdf.Failures(unchecked2b.Pdf!, "2b"));
        Assert.Null(checked2b.Pdf);
        Assert.Equal("SPDF-IMG-001", Assert.Single(checked2b.Diagnostics).Code);
    }

    [ValidatorFact("mutool")]
    [Spec("IMG-001/R5")]
    public void Colours_RenderAsInTheSourceImages()
    {
        // Each image is 16 × 16 pixels of one colour, or a left and right half, drawn 40 points wide.
        (RasterImage Image, (int, int, int) Left, (int, int, int) Right, int Tolerance)[] cases =
        [
            (Png(TestPng.Rgb, 8, static _ => [10, 200, 30]), (10, 200, 30), (10, 200, 30), 2),
            (Png(TestPng.Rgb, 16, static x => x < 8 ? [65535, 0, 0] : [0, 0, 65535]), (255, 0, 0), (0, 0, 255), 2),
            (Png(TestPng.Rgb, 8, static x => x < 8 ? [1, 2, 3] : [250, 120, 0], interlaced: true), (1, 2, 3), (250, 120, 0), 2),
            (Png(TestPng.Gray, 1, static x => [x < 8 ? 0 : 1]), (0, 0, 0), (255, 255, 255), 2),
            (Png(TestPng.Gray, 8, static _ => [128]), (128, 128, 128), (128, 128, 128), 4),
            (Png(TestPng.Indexed, 4, static x => [x < 8 ? 0 : 1], palette: [200, 0, 100, 0, 90, 180]), (200, 0, 100), (0, 90, 180), 2),

            // Transparency over the white page: half-transparent red, then fully transparent.
            (Png(TestPng.Rgba, 8, static x => x < 8 ? [255, 0, 0, 128] : [255, 0, 0, 0]), (255, 127, 127), (255, 255, 255), 3),
            (Png(TestPng.Rgba, 16, static x => x < 8 ? [0, 0, 65535, 65535] : [0, 0, 65535, 0]), (0, 0, 255), (255, 255, 255), 2),
            (Png(TestPng.GrayAlpha, 8, static x => x < 8 ? [0, 255] : [0, 0]), (0, 0, 0), (255, 255, 255), 4),
            (Png(TestPng.Indexed, 8, static x => [x < 8 ? 0 : 1], palette: [0, 128, 0, 0, 0, 0], transparency: [255, 0]), (0, 128, 0), (255, 255, 255), 2),
            (Png(TestPng.Rgb, 8, static x => x < 8 ? [9, 9, 9] : [0, 200, 0], transparency: [0, 9, 0, 9, 0, 9]), (255, 255, 255), (0, 200, 0), 2),

            (Jpeg(3, TestJpeg.YCbCr(200, 40, 90)), (200, 40, 90), (200, 40, 90), 4),
            (Jpeg(1, [100]), (100, 100, 100), (100, 100, 100), 6),

            // Red as CMYK: Adobe files store the values inverted, others as they are. The test profile is coarse.
            (Jpeg(4, [255, 0, 0, 255], adobeTransform: 0, iccProfile: TestIcc.Cmyk), (255, 0, 0), (255, 0, 0), 16),
            (Jpeg(4, [0, 255, 255, 0], iccProfile: TestIcc.Cmyk), (255, 0, 0), (255, 0, 0), 16),
        ];

        var document = new DocumentBuilder();
        var page = document.AddPage(200, 200);
        page.BeginArtifact();
        for (var i = 0; i < cases.Length; i++)
        {
            page.DrawImage(cases[i].Image, i % 4 * 50, i / 4 * 50, 40, 40);
        }

        page.End();
        var rendered = MuPdf.Render(Render(document, ConformanceProfile.None));

        var failures = new List<string>();
        for (var i = 0; i < cases.Length; i++)
        {
            var (_, left, right, tolerance) = cases[i];
            Check(i, "left", rendered.At((i % 4 * 50) + 10, (i / 4 * 50) + 20), left, tolerance);
            Check(i, "right", rendered.At((i % 4 * 50) + 30, (i / 4 * 50) + 20), right, tolerance);
        }

        Assert.Empty(failures);

        void Check(int index, string side, (int R, int G, int B) actual, (int R, int G, int B) expected, int tolerance)
        {
            if (Math.Abs(actual.R - expected.R) > tolerance
                || Math.Abs(actual.G - expected.G) > tolerance
                || Math.Abs(actual.B - expected.B) > tolerance)
            {
                failures.Add($"case {index} {side}: expected {expected}, got {actual}");
            }
        }
    }

    [ValidatorFact("mutool")]
    [Spec("IMG-001/R5")]
    public void ExifOrientations_RenderUpright()
    {
        // Stored blocks: A top left, B top right, C bottom left, D bottom right.
        const int A = 30, B = 90, C = 160, D = 230;

        // What a viewer must show for orientations 1 to 8: top left, top right, bottom left, bottom right.
        int[][] upright =
        [
            [A, B, C, D], [B, A, D, C], [D, C, B, A], [C, D, A, B],
            [A, C, B, D], [C, A, D, B], [D, B, C, A], [B, D, A, C],
        ];

        var document = new DocumentBuilder();
        var page = document.AddPage(200, 100);
        page.BeginArtifact();
        for (var i = 0; i < 8; i++)
        {
            var data = TestJpeg.Encode(2, 2, 3, static (x, y) => [y == 0 ? (x == 0 ? A : B) : (x == 0 ? C : D), 128, 128], orientation: i + 1);
            page.DrawImage(TestImages.Jpeg(data), i % 4 * 50, 50 - (i / 4 * 50), 40, 40);
        }

        page.End();
        var rendered = MuPdf.Render(Render(document, ConformanceProfile.None));

        for (var i = 0; i < 8; i++)
        {
            var (x, y) = (i % 4 * 50, 50 - (i / 4 * 50));
            int[] actual = [rendered.At(x + 10, y + 30).Red, rendered.At(x + 30, y + 30).Red, rendered.At(x + 10, y + 10).Red, rendered.At(x + 30, y + 10).Red];

            Assert.True(
                actual.Zip(upright[i]).All(static pair => Math.Abs(pair.First - pair.Second) <= 4),
                $"Orientation {i + 1}: expected [{string.Join(',', upright[i])}], got [{string.Join(',', actual)}]");
        }
    }

    private static CosRevision Render(DocumentBuilder document, ConformanceProfile profile)
    {
        var result = ConformanceRenderer.Render(document, profile);
        Assert.Empty(result.Diagnostics);
        return result.Pdf!;
    }

    // One tagged figure per kind of image, on one page.
    private static DocumentBuilder Gallery(params RasterImage[] extra)
    {
        RasterImage[] images =
        [
            Jpeg(3, TestJpeg.YCbCr(200, 40, 90)),
            Jpeg(3, TestJpeg.YCbCr(20, 40, 90), iccProfile: TestIcc.Rgb),
            Jpeg(1, [100]),
            Jpeg(4, [0, 40, 80, 120], adobeTransform: 2, iccProfile: TestIcc.Cmyk),
            TestImages.Jpeg(TestJpeg.Encode(2, 1, 3, static (_, _) => [90, 128, 128], orientation: 6, frameMarker: 0xC0)),
            Png(TestPng.Gray, 1, static x => [x % 2]),
            Png(TestPng.Gray, 16, static x => [x * 4000], iccProfile: TestIcc.Gray),
            Png(TestPng.Rgb, 8, static x => [x, 0, 0], iccProfile: TestIcc.Rgb),
            Png(TestPng.Rgb, 8, static x => [x, x, x], transparency: [0, 3, 0, 3, 0, 3]),
            Png(TestPng.Rgb, 8, static x => [0, x * 16, 0], interlaced: true),
            Png(TestPng.Indexed, 2, static x => [x % 3], palette: [255, 0, 0, 0, 255, 0, 0, 0, 255], transparency: [128]),
            Png(TestPng.GrayAlpha, 8, static x => [x * 16, 255 - (x * 16)]),
            Png(TestPng.Rgba, 8, static x => [x * 16, 0, 0, x * 16]),
            Png(TestPng.Rgba, 16, static x => [0, 0, x * 4000, x * 4000]),
            .. extra,
        ];

        var document = new DocumentBuilder { Title = "Images", Language = "en" };
        var page = document.AddPage(595, 842);
        for (var i = 0; i < images.Length; i++)
        {
            page.BeginElement(document.Structure.Add(StructureRole.Figure, $"Test image {i + 1}"));
            page.DrawImage(images[i], 40 + (i % 4 * 130), 700 - (i / 4 * 130), 100, 100);
            page.End();
        }

        return document;
    }

    private static PngImage Png(
        int colorType,
        int depth,
        Func<int, int[]> column,
        byte[]? palette = null,
        byte[]? transparency = null,
        byte[]? iccProfile = null,
        bool interlaced = false) =>
        TestImages.Png(TestPng.Encode(16, 16, colorType, depth, (x, _) => column(x), palette, transparency, iccProfile, interlaced));

    private static JpegImage Jpeg(int components, int[] values, int? adobeTransform = null, byte[]? iccProfile = null) =>
        TestImages.Jpeg(TestJpeg.Encode(2, 2, components, (_, _) => values, adobeTransform, iccProfile: iccProfile));
}
