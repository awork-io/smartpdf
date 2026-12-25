using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Model;
using SmartPdf.Svg;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>SVG text in a tagged figure is real, searchable PDF text.</summary>
public sealed class SvgTextConformanceTests
{
    private const int Size = 200;

    private const string Chart = """
        <svg xmlns="http://www.w3.org/2000/svg" width="200pt" height="200pt" viewBox="0 0 200 200">
          <clipPath id="left"><rect x="-10" y="-190" width="100" height="200"/></clipPath>
          <text x="10" y="40" font-size="20">Umsatz <tspan font-weight="bold" fill="#dc2626">4.200 €</tspan></text>
          <text x="100" y="80" font-size="30" text-anchor="end">HHHH</text>
          <text x="100" y="120" font-size="30" text-anchor="start">HHHH</text>
          <text x="100" y="160" font-size="30" text-anchor="middle" opacity="0.5">HHHH</text>
          <text transform="translate(10 190)" font-size="20" font-style="italic" clip-path="url(#left)">Hidden on the right HHHHHHHHHH</text>
        </svg>
        """;

    [ValidatorFact("verapdf")]
    [Spec("SVG-001/R9")]
    public void SvgText_PassesBothProfilesAndQpdf()
    {
        var pdf = Render();

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("verapdf")]
    [Spec("SVG-001/R9")]
    public void SvgText_PassesThePdf20Profiles()
    {
        var pdf = Render(ConformanceProfile.PdfA4, ConformanceProfile.PdfUA2);

        Assert.Empty(VeraPdf.Failures(pdf, "4"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua2"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("qpdf")]
    [Spec("SVG-001/R9")]
    public void SvgText_PassesQpdf() => PdfValidators.AssertQpdfClean(Render());

    [ValidatorFact("pdftotext")]
    [Spec("SVG-001/R9")]
    public void SvgText_IsExtractedVerbatim()
    {
        var text = Extract(Render());

        Assert.Contains("Umsatz 4.200 €", text, StringComparison.Ordinal);
        Assert.Contains("HHHH", text, StringComparison.Ordinal);
    }

    [ValidatorFact("mutool")]
    [Spec("SVG-001/R9")]
    public void SvgText_IsPaintedAtItsAnchors()
    {
        var rendered = MuPdf.Render(Render());

        // The rows of each anchored text, above its baseline, left and right of x = 100.
        Assert.True(Ink(rendered, 0, 100, 55, 80) > 100);
        Assert.Equal(0, Ink(rendered, 101, 200, 55, 80));
        Assert.Equal(0, Ink(rendered, 0, 99, 95, 120));
        Assert.True(Ink(rendered, 100, 200, 95, 120) > 100);
        Assert.True(Ink(rendered, 60, 100, 135, 160) > 50);
        Assert.True(Ink(rendered, 100, 140, 135, 160) > 50);

        // The clip path cuts the last line off.
        Assert.True(Ink(rendered, 0, 100, 175, 195) > 50);
        Assert.Equal(0, Ink(rendered, 101, 200, 175, 195));

        // The bold part is red.
        Assert.Contains(
            Enumerable.Range(80, 80).SelectMany(x => Enumerable.Range(26, 14).Select(y => rendered.At(x, Size - 1 - y))),
            static colour => colour.Red > 180 && colour.Green < 80);
    }

    // A writer on its own embeds a CFF font for the text.
    [ValidatorFact("pdftotext")]
    [Spec("SVG-001/R9")]
    public void StandaloneForm_WithACffFont_HasExtractableText()
    {
        var graphic = SvgDocument.Parse("<svg viewBox=\"0 0 200 50\"><text x=\"5\" y=\"30\">Libertinus office 123</text></svg>");
        var writer = new CosWriter();
        var catalog = writer.Reserve();
        var pages = writer.Reserve();
        var page = writer.Reserve();
        var contents = writer.WriteObject(new CosStream(Encoding.ASCII.GetBytes("q /Svg Do Q\n")));
        var font = TestFonts.Parse(TestFonts.Bytes("LibertinusSerif-Regular.otf"));
        var form = SvgPdfWriter.Write(writer, graphic, new SvgWriteOptions { Font = font }, out var diagnostics);
        writer.WriteObject(page, new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = pages,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(150), new CosReal(37.5) },
            ["Resources"] = new CosDictionary { ["XObject"] = new CosDictionary { ["Svg"] = form } },
            ["Contents"] = contents,
        });
        writer.WriteObject(pages, new CosDictionary { ["Type"] = new CosName("Pages"), ["Kids"] = new CosArray { page }, ["Count"] = new CosInteger(1) });
        writer.WriteObject(catalog, new CosDictionary { ["Type"] = new CosName("Catalog"), ["Pages"] = pages });
        var pdf = writer.Finish(new CosDictionary { ["Root"] = catalog });

        Assert.Empty(diagnostics);
        Assert.Contains("Libertinus office 123", Extract(pdf), StringComparison.Ordinal);
    }

    // Pixels that are not white, between two x and two y positions of the SVG.
    private static int Ink(MuPdf page, int left, int right, int top, int bottom) =>
        Enumerable.Range(left, right - left)
            .Sum(x => Enumerable.Range(top, bottom - top).Count(y => page.At(x, Size - 1 - y) != (255, 255, 255)));

    private static string Extract(CosRevision pdf)
    {
        var text = string.Empty;
        PdfValidators.WithFile(pdf, path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", path, "-");
            Assert.True(exitCode == 0 && error.Length == 0, output + error);
            text = output;
        });
        return text;
    }

    private static CosRevision Render(params ConformanceProfile[] profiles)
    {
        var result = Pdf.Render(new PdfDocument
        {
            Title = "Chart",
            Language = "de",
            Conformance = profiles.Length > 0 ? [.. profiles] : [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Resources = [new("chart", ResourceSource.Inline(Encoding.UTF8.GetBytes(Chart)))],
            Sections =
            [
                new Section
                {
                    Page = new PageSetup
                    {
                        Size = new PageSize { Width = Length.Pt(Size), Height = Length.Pt(Size) },
                        Margin = Edges.All(Length.Pt(0)),
                    },
                    Content = [new Image("chart") { Alt = "Revenue", Width = Length.Pt(Size) }],
                },
            ],
        });
        Assert.Empty(result.Diagnostics);
        return result.Revision!;
    }
}
