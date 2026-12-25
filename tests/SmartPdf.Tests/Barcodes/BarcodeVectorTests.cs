using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Barcodes;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Model;
using SmartPdf.Svg;
using Xunit;

namespace SmartPdf.Tests.Barcodes;

public sealed partial class BarcodeVectorTests
{
    [Fact]
    [Spec("BAR-001/R1")]
    public void QrSvg_PaintsEveryDarkModuleInsideAQuietZoneOfFour()
    {
        var matrix = QrCode.Encode("vector");

        var graphic = Parse(matrix.ToSvg());

        var side = matrix.Size + 8;
        AssertSize(side * 2, side * 2, graphic);
        AssertModules(matrix, 4, Covered(graphic, side, side));
    }

    [Fact]
    [Spec("BAR-001/R1")]
    public void QrSizeQuietZoneAndColours_AreConfigurable()
    {
        var matrix = QrCode.Encode("vector");

        var svg = matrix.ToSvg(moduleSize: 1.5, quietZone: 0, foreground: Color.Parse("#102030"), background: Color.Rgba(0, 0, 0, 0));
        var graphic = Parse(svg);

        AssertSize(matrix.Size * 1.5, matrix.Size * 1.5, graphic);
        Assert.Contains("#102030", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("<rect", svg, StringComparison.Ordinal);
        AssertModules(matrix, 0, Covered(graphic, matrix.Size, matrix.Size));
    }

    [Fact]
    [Spec("BAR-001/R1")]
    public void QrForm_IsOnePathOfRectangles()
    {
        var matrix = QrCode.Encode("vector");

        var graphic = matrix.ToVectorGraphic(moduleSize: 3, foreground: Color.Rgb(255, 0, 0), background: Color.Rgb(0, 0, 255));
        var (objects, content) = Write(graphic);

        var side = (matrix.Size + 8) * 3;
        Assert.Equal((side, side), (graphic.Width, graphic.Height));
        Assert.Contains("/Subtype /Form", objects, StringComparison.Ordinal);
        Assert.Contains($"/BBox [0 0 {side} {side}]", objects, StringComparison.Ordinal);
        Assert.StartsWith($"0 0 1 rg\n0 0 {side} {side} re\nf\n1 0 0 rg\n", content, StringComparison.Ordinal);
        Assert.EndsWith("re\nf\n", content, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(content, "(?m)^f$"));
        Assert.DoesNotContain("/Image", objects, StringComparison.Ordinal);

        // The top left finder pattern starts with a bar of 7 modules; PDF counts from the bottom.
        Assert.Contains($"\n12 {side - 15} 21 3 re\n", content, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("BAR-001/R3")]
    public void BarSvg_HasTheModulesBetweenTheQuietZones()
    {
        var barcode = Code128.Encode("INV-7");

        var graphic = Parse(barcode.ToSvg());

        var width = barcode.ModuleCount + 20;
        AssertSize(width, 50, graphic);
        var covered = Covered(graphic, width, 50);
        for (var x = 0; x < width; x++)
        {
            var dark = x >= 10 && x < width - 10 && barcode[x - 10];
            Assert.True(covered[0, x] == dark && covered[49, x] == dark, $"Module {x - 10}");
        }
    }

    [Fact]
    [Spec("BAR-001/R3")]
    public void EanGuardBars_AreFiveModulesLonger()
    {
        var barcode = Ean13.Encode("5901234123457");

        var graphic = Parse(barcode.ToSvg(moduleWidth: 2, barHeight: 40));

        AssertSize((95 + 18) * 2, 50, graphic);
        var covered = Covered(graphic, 95 + 18, 25);
        for (var module = 0; module < 95; module++)
        {
            var guard = module < 3 || module is >= 45 and < 50 || module >= 92;
            Assert.Equal(barcode[module], covered[19, module + 11]);
            Assert.Equal(barcode[module] && guard, covered[24, module + 11]);
        }
    }

    [Fact]
    [Spec("BAR-001/R3")]
    public void BarForm_IsOnePathOfRectangles()
    {
        var barcode = Code128.Encode("12");

        var graphic = barcode.ToVectorGraphic(moduleWidth: 0.5, barHeight: 30, quietZone: 12);
        var (objects, content) = Write(graphic);

        Assert.Equal(((barcode.ModuleCount + 24) * 0.5, 30), (graphic.Width, graphic.Height));
        Assert.StartsWith("1 g\n0 0 35 30 re\nf\n0 g\n6 0 1 30 re\n", content, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(content, "(?m)^f$"));
        Assert.DoesNotContain("/Image", objects, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("BAR-001/R4")]
    public void DocumentWithBarcodes_HasNoRasterImageAndIsDeterministic()
    {
        var first = Render();

        Assert.Equal(first, Render());
        var text = Encoding.Latin1.GetString(first);
        Assert.Contains("/Subtype /Form", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/Subtype /Image", text, StringComparison.Ordinal);

        static byte[] Render()
        {
            var svg = EpcQrCode.Encode(new EpcPayment { BeneficiaryName = "Muster GmbH", Iban = "DE89370400440532013000" }).ToSvg();
            var result = Pdf.Render(new PdfDocument
            {
                Title = "Barcodes",
                Language = "en",
                Resources = [new("qr", ResourceSource.Inline(Encoding.UTF8.GetBytes(svg)))],
                Sections = [new Section { Content = [new Image("qr") { Alt = "Payment QR code" }] }],
            });

            Assert.Empty(result.Diagnostics);
            return result.Pdf.ToArray();
        }
    }

    [Fact]
    [Spec("BAR-001/R1")]
    [Spec("BAR-001/R3")]
    public void SizesAndColoursThatCannotBePainted_Throw()
    {
        var matrix = QrCode.Encode("x");
        var barcode = Ean13.Encode("590123412345");

        Assert.Throws<ArgumentOutOfRangeException>(() => matrix.ToSvg(moduleSize: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => matrix.ToSvg(moduleSize: double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => matrix.ToVectorGraphic(quietZone: -1));
        Assert.Throws<ArgumentException>(() => matrix.ToSvg(foreground: Color.Rgba(0, 0, 0, 0)));
        Assert.Throws<ArgumentException>(() => matrix.ToSvg(background: Color.Rgba(255, 255, 255, 128)));
        Assert.Throws<ArgumentOutOfRangeException>(() => barcode.ToSvg(barHeight: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => barcode.ToVectorGraphic(moduleWidth: double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => barcode[95]);
    }

    private static SvgGraphic Parse(string svg)
    {
        var graphic = SvgDocument.Parse(svg);
        Assert.Empty(graphic.Diagnostics);
        return graphic;
    }

    private static void AssertSize(double width, double height, SvgGraphic graphic)
    {
        Assert.Equal(width, graphic.WidthInPoints, 3);
        Assert.Equal(height, graphic.HeightInPoints, 3);
    }

    // Which unit squares of the view box the rectangles of the one dark path cover.
    private static bool[,] Covered(SvgGraphic graphic, int width, int height)
    {
        var path = Assert.IsType<SvgPathCommand>(graphic.Commands[^1]);
        var covered = new bool[height, width];
        var points = new List<SvgPoint>();
        foreach (var segment in path.Segments)
        {
            if (segment.Verb != SvgPathVerb.Close)
            {
                points.Add(segment.End);
                continue;
            }

            var (left, right) = ((int)Math.Round(points.Min(static p => p.X)), (int)Math.Round(points.Max(static p => p.X)));
            var (top, bottom) = (points.Min(static p => p.Y), points.Max(static p => p.Y));
            for (var y = 0; y < height; y++)
            {
                for (var x = left; x < right; x++)
                {
                    // Sample the middle of a row of the view box.
                    covered[y, x] |= y + 0.5 > top && y + 0.5 < bottom;
                }
            }

            points.Clear();
        }

        return covered;
    }

    private static void AssertModules(QrMatrix matrix, int quietZone, bool[,] covered)
    {
        var side = matrix.Size + (2 * quietZone);
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                var (row, column) = (y - quietZone, x - quietZone);
                var dark = row >= 0 && column >= 0 && row < matrix.Size && column < matrix.Size && matrix[row, column];
                Assert.True(covered[y, x] == dark, $"Module ({row}, {column})");
            }
        }
    }

    // The file of a form alone as text, and its inflated content stream.
    private static (string Objects, string Content) Write(IVectorGraphic graphic)
    {
        var writer = new CosWriter();
        var form = writer.Reserve();
        graphic.WriteFormXObject(writer, form);
        var catalog = writer.WriteObject(new CosDictionary { ["Type"] = new CosName("Catalog"), ["Form"] = form });
        var bytes = writer.Finish(new CosDictionary { ["Root"] = catalog }).Bytes.ToArray();

        var text = Encoding.Latin1.GetString(bytes);
        var match = StreamHeader().Match(text);
        var length = int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture);
        using var source = new ZLibStream(new MemoryStream(bytes, match.Index + match.Length, length), CompressionMode.Decompress);
        using var inflated = new MemoryStream();
        source.CopyTo(inflated);
        return (text, Encoding.ASCII.GetString(inflated.ToArray()));
    }

    [GeneratedRegex(@"/Length (\d+) >>\nstream\n")]
    private static partial Regex StreamHeader();
}
