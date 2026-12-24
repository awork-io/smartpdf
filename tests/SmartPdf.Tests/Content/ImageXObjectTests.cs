using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Core.Imaging;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Imaging;
using Xunit;

namespace SmartPdf.Tests.Content;

public sealed class ImageXObjectTests
{
    [Fact]
    [Spec("IMG-001/R3")]
    public void Jpeg_IsEmbeddedUnchanged()
    {
        var data = TestJpeg.Encode(3, 2, 3, static (_, _) => [120, 128, 128]);
        var pdf = Write(TestImages.Jpeg(data));

        var image = ImageObject(pdf);

        Assert.Equal(
            $"<< /Type /XObject /Subtype /Image /Width 24 /Height 16 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {data.Length} >>",
            PdfObjects.Dictionary(pdf, image));
        Assert.Equal(data, PdfObjects.RawStream(pdf, image));
    }

    [Theory]
    [InlineData(1, null, "/DeviceGray", false)]
    [InlineData(4, null, "/DeviceCMYK", false)]
    [InlineData(4, 2, "/DeviceCMYK", true)]
    [Spec("IMG-001/R3")]
    public void ColorSpace_MatchesTheImage(int components, int? transform, string colorSpace, bool inverted)
    {
        var data = TestJpeg.Encode(1, 1, components, (_, _) => [.. Enumerable.Repeat(50, components)], transform);

        var pdf = Write(TestImages.Jpeg(data));
        var dictionary = PdfObjects.Dictionary(pdf, ImageObject(pdf));

        Assert.Contains($"/ColorSpace {colorSpace} ", dictionary, StringComparison.Ordinal);
        Assert.Equal(inverted, dictionary.Contains("/Decode [1 0 1 0 1 0 1 0]", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    [Spec("IMG-001/R3")]
    public void IccProfile_BecomesAnIccBasedColorSpace(int components)
    {
        var profile = components == 1 ? TestIcc.Gray : components == 3 ? TestIcc.Rgb : TestIcc.Cmyk;
        var data = TestJpeg.Encode(1, 1, components, (_, _) => [.. Enumerable.Repeat(50, components)], iccProfile: profile);

        var pdf = Write(TestImages.Jpeg(data));
        var dictionary = PdfObjects.Dictionary(pdf, ImageObject(pdf));
        var icc = int.Parse(Regex.Match(dictionary, @"/ColorSpace \[/ICCBased (\d+) 0 R\]").Groups[1].Value, CultureInfo.InvariantCulture);

        Assert.StartsWith($"<< /N {components} /Filter /FlateDecode ", PdfObjects.Dictionary(pdf, icc), StringComparison.Ordinal);
        Assert.Equal(profile, PdfObjects.Stream(pdf, icc));
    }

    [Fact]
    [Spec("IMG-001/R3")]
    public void OpaquePng_KeepsItsCompressedRows()
    {
        var png = TestPng.Encode(7, 6, TestPng.Rgb, 16, static (x, y) => [x, y, 500]);

        var pdf = Write(TestImages.Png(png));
        var image = ImageObject(pdf);
        var data = TestPng.Chunks(png).Single(static c => c.Type == "IDAT").Data;

        Assert.Equal(
            "<< /Type /XObject /Subtype /Image /Width 7 /Height 6 /ColorSpace /DeviceRGB /BitsPerComponent 16 " +
            $"/Filter /FlateDecode /DecodeParms << /Predictor 15 /Colors 3 /BitsPerComponent 16 /Columns 7 >> /Length {data.Length} >>",
            PdfObjects.Dictionary(pdf, image));
        Assert.Equal(data, PdfObjects.RawStream(pdf, image));
    }

    [Fact]
    [Spec("IMG-001/R3")]
    public void PngAlpha_BecomesASoftMask()
    {
        var png = TestImages.Png(TestPng.Encode(3, 2, TestPng.Rgba, 8, static (x, y) => [x, y, 7, x * 100]));

        var pdf = Write(png);
        var image = ImageObject(pdf);
        var dictionary = PdfObjects.Dictionary(pdf, image);
        var mask = PdfObjects.Reference(dictionary, "SMask");

        Assert.DoesNotContain("/DecodeParms", dictionary, StringComparison.Ordinal);
        Assert.Equal(png.Data.ToArray(), PdfObjects.Stream(pdf, image));
        Assert.StartsWith(
            "<< /Type /XObject /Subtype /Image /Width 3 /Height 2 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode ",
            PdfObjects.Dictionary(pdf, mask),
            StringComparison.Ordinal);
        Assert.Equal(new byte[] { 0, 100, 200, 0, 100, 200 }, PdfObjects.Stream(pdf, mask));
    }

    [Fact]
    [Spec("IMG-001/R3")]
    public void PalettePng_UsesAnIndexedColorSpace()
    {
        byte[] palette = [255, 0, 0, 0, 255, 0, 0, 0, 255];
        var png = TestPng.Encode(3, 1, TestPng.Indexed, 2, static (x, _) => [x], palette, iccProfile: TestIcc.Rgb);

        var pdf = Write(TestImages.Png(png));
        var dictionary = PdfObjects.Dictionary(pdf, ImageObject(pdf));

        Assert.Matches(@"/ColorSpace \[/Indexed \[/ICCBased \d+ 0 R\] 2 <FF000000FF000000FF>\] /BitsPerComponent 2 ", dictionary);
        Assert.Contains("/Colors 1 /BitsPerComponent 2 /Columns 3", dictionary, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, "80 0 0 40 10 20")]
    [InlineData(2, "-80 0 0 40 90 20")]
    [InlineData(3, "-80 0 0 -40 90 60")]
    [InlineData(4, "80 0 0 -40 10 60")]
    [InlineData(5, "0 -40 -80 0 90 60")]
    [InlineData(6, "0 -40 80 0 10 60")]
    [InlineData(7, "0 40 80 0 10 20")]
    [InlineData(8, "0 40 -80 0 90 20")]
    [Spec("IMG-001/R3")]
    public void Orientation_IsAppliedByTheImageMatrix(int orientation, string matrix)
    {
        var image = TestImages.Jpeg(TestJpeg.Encode(2, 1, 3, static (_, _) => [9, 128, 128], orientation: orientation));

        // The box (10, 20, 80 × 40) is where the upright picture goes.
        var pdf = Write(image);
        var page = PdfObjects.Dictionary(pdf, PageObject(pdf));
        var content = Encoding.Latin1.GetString(PdfObjects.Stream(pdf, PdfObjects.Reference(page, "Contents")));

        Assert.Equal($"/Artifact BMC\nq\n{matrix} cm\n/Im1 Do\nQ\nEMC\n", content);
    }

    [Fact]
    [Spec("IMG-001/R3")]
    public void SameImageDrawnTwice_IsEmbeddedOnce()
    {
        var image = TestImages.Png(TestPng.Encode(1, 1, TestPng.Gray, 8, static (_, _) => [1]));
        var document = new DocumentBuilder();
        for (var i = 0; i < 2; i++)
        {
            var page = document.AddPage(100, 100);
            page.BeginArtifact();
            page.DrawImage(image, 0, 0, 10, 10);
            page.DrawImage(image, 20, 20, 10, 10);
            page.End();
        }

        var pdf = document.Write(new DocumentSettings(PdfA2b: false, PdfUA1: false));
        var text = CosText.Latin1(pdf.Bytes);

        Assert.Single(Regex.Matches(text, "/Subtype /Image"));
        Assert.Equal(2, Regex.Count(text, @"/XObject << /Im1 \d+ 0 R >>"));
        Assert.DoesNotContain("/Interpolate", text, StringComparison.Ordinal);
    }

    private static CosRevision Write(RasterImage image)
    {
        var document = new DocumentBuilder();
        var page = document.AddPage(100, 100);
        page.BeginArtifact();
        page.DrawImage(image, 10, 20, 80, 40);
        page.End();
        return document.Write(new DocumentSettings(PdfA2b: false, PdfUA1: false));
    }

    private static int PageObject(CosRevision pdf) =>
        PdfObjects.Reference(PdfObjects.Dictionary(pdf, 2), "Kids");

    private static int ImageObject(CosRevision pdf) =>
        PdfObjects.Reference(PdfObjects.Dictionary(pdf, PageObject(pdf)), "Im1");
}
