using System.Diagnostics.CodeAnalysis;
using System.Text;
using SmartPdf.Barcodes;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Svg;
using SmartPdf.Tests;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>
/// A payment QR code, a Code 128 and an EAN-13 barcode in a PDF/A-2b and PDF/UA-1 document, once as SVG images and
/// once as vector graphics.
/// </summary>
public sealed class BarcodeConformanceTests
{
    // One rendered pixel is one point, and every module starts on a whole point.
    private const int PageWidth = 440;
    private const int PageHeight = 320;
    private const int Margin = 20;
    private const int Module = 2;
    private const int BarHeight = 40;
    private const int Gap = 10;

    private static readonly QrMatrix Payment = EpcQrCode.Encode(new EpcPayment
    {
        BeneficiaryName = "Muster GmbH",
        Iban = "DE89 3704 0044 0532 0130 00",
        Bic = "COBADEFFXXX",
        Amount = 119m,
        Text = "Invoice 2026-000123",
    });

    private static readonly LinearBarcode Shipment = Code128.Encode("INV-2026-000123");

    private static readonly LinearBarcode Article = Ean13.Encode("400638133393");

    // Embedded as SVG images, then as vector graphics.
    private static readonly bool[] Forms = [false, true];

    [ValidatorFact("verapdf")]
    [Spec("BAR-001/R4")]
    public void DocumentWithBarcodes_PassesBothProfilesAndQpdf()
    {
        foreach (var forms in Forms)
        {
            var pdf = Render(forms);

            Assert.Empty(VeraPdf.Failures(pdf, "2b"));
            Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
            PdfValidators.AssertQpdfClean(pdf);
        }
    }

    [ValidatorFact("qpdf")]
    [Spec("BAR-001/R4")]
    public void DocumentWithBarcodes_PassesQpdfAndHasNoRasterImage()
    {
        foreach (var forms in Forms)
        {
            var pdf = Render(forms);

            PdfValidators.AssertQpdfClean(pdf);
            Assert.DoesNotContain("/Subtype /Image", Encoding.Latin1.GetString(pdf.Bytes.Span), StringComparison.Ordinal);
        }
    }

    [ValidatorFact("mutool")]
    [Spec("BAR-001/R4")]
    public void EveryModule_IsPaintedInItsColour()
    {
        foreach (var forms in Forms)
        {
            AssertModules(MuPdf.Render(Render(forms)));
        }
    }

    private static void AssertModules(MuPdf rendered)
    {
        // Pixels are counted from the top, PDF coordinates from the bottom.
        void Expect(int left, int top, bool dark, string what)
        {
            for (var y = top; y < top + Module; y++)
            {
                for (var x = left; x < left + Module; x++)
                {
                    var (red, green, blue) = rendered.At(x, PageHeight - 1 - y);
                    Assert.True(
                        dark ? red < 8 && green < 8 && blue < 8 : red > 247 && green > 247 && blue > 247,
                        $"{what} at ({x}, {y}) is ({red}, {green}, {blue})");
                }
            }
        }

        // The QR code with its quiet zone of 4 modules.
        var side = Payment.Size + 8;
        for (var row = 0; row < side; row++)
        {
            for (var column = 0; column < side; column++)
            {
                var inside = row >= 4 && column >= 4 && row < side - 4 && column < side - 4;
                Expect(
                    Margin + (column * Module), Margin + (row * Module), inside && Payment[row - 4, column - 4], $"QR module ({row - 4}, {column - 4})");
            }
        }

        var top = Margin + (side * Module) + Gap;
        foreach (var (name, barcode, guardModules) in new[] { ("Code 128", Shipment, 0), ("EAN-13", Article, 5) })
        {
            var width = barcode.LeftQuietZone + barcode.ModuleCount + barcode.RightQuietZone;
            for (var x = 0; x < width; x++)
            {
                var module = x - barcode.LeftQuietZone;
                var dark = module >= 0 && module < barcode.ModuleCount && barcode[module];
                var guard = guardModules > 0 && (module is >= 0 and < 3 or >= 45 and < 50 or >= 92);
                var left = Margin + (x * Module);
                Expect(left, top, dark, $"{name} module {module}");
                Expect(left, top + BarHeight - Module, dark, $"{name} module {module}");
                if (guardModules > 0)
                {
                    Expect(left, top + BarHeight + (guardModules * Module) - Module, dark && guard, $"{name} below module {module}");
                }
            }

            top += BarHeight + (guardModules * Module) + Gap;
        }
    }

    private static CosRevision Render(bool forms)
    {
        (string Name, string Alt, Func<string> Svg, IVectorGraphic Form)[] barcodes =
        [
            ("girocode", "SEPA payment QR code for invoice 2026-000123", () => Payment.ToSvg(Module),
                Payment.ToVectorGraphic(Module)),
            ("shipment", "Code 128 barcode INV-2026-000123", () => Shipment.ToSvg(Module, BarHeight),
                Shipment.ToVectorGraphic(Module, BarHeight)),
            ("article", "EAN-13 barcode 4006381333931", () => Article.ToSvg(Module, BarHeight),
                Article.ToVectorGraphic(Module, BarHeight)),
        ];

        var document = new PdfDocument
        {
            Title = "Barcodes",
            Language = "en",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Resources = [.. barcodes.Select(b => new KeyValuePair<string, ResourceSource>(
                b.Name, ResourceSource.Inline(Encoding.UTF8.GetBytes(forms ? b.Name : b.Svg()))))],
            Sections =
            [
                new Section
                {
                    Page = new PageSetup
                    {
                        Size = new PageSize { Width = Length.Pt(PageWidth), Height = Length.Pt(PageHeight) },
                        Margin = Edges.All(Length.Pt(Margin)),
                    },
                    Content =
                    [
                        new Image("girocode") { Alt = barcodes[0].Alt },
                        new Spacer(Length.Pt(Gap)),
                        new Image("shipment") { Alt = barcodes[1].Alt },
                        new Spacer(Length.Pt(Gap)),
                        new Image("article") { Alt = barcodes[2].Alt },
                    ],
                },
            ],
        };

        var options = forms
            ? new RenderOptions { VectorDecoder = new Named(barcodes.ToDictionary(b => b.Name, b => b.Form)) }
            : null;
        var result = Pdf.Render(document, options);
        Assert.Empty(result.Diagnostics);
        Assert.Single(result.Layout.Pages);
        return result.Revision!;
    }

    // Stands for a host that passes its vector graphics to the layout: the resource holds the name of the graphic.
    private sealed class Named(Dictionary<string, IVectorGraphic> graphics) : IVectorGraphicDecoder
    {
        public bool TryDecode(ReadOnlySpan<byte> data, [NotNullWhen(true)] out IVectorGraphic? graphic, out NodeList<Diagnostic> diagnostics)
        {
            diagnostics = [];
            return graphics.TryGetValue(Encoding.UTF8.GetString(data), out graphic);
        }
    }
}
