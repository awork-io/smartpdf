using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using SmartPdf.Svg;
using Xunit;
using static SmartPdf.Tests.Svg.SvgSample;

namespace SmartPdf.Tests.Svg;

public sealed partial class SvgPdfWriterTests
{
    [Fact]
    [Spec("SVG-001/R3")]
    public void Form_HasBoundingBoxInSvgUnitsAndAFlippingMatrixInPoints()
    {
        var (objects, _) = Write(Wrap("<rect width=\"10\" height=\"10\"/>", "viewBox=\"0 0 200 100\""));

        Assert.Contains("/Type /XObject /Subtype /Form", objects, StringComparison.Ordinal);
        Assert.Contains("/BBox [0 0 200 100]", objects, StringComparison.Ordinal);
        Assert.Contains("/Matrix [0.75 0 0 -0.75 0 75]", objects, StringComparison.Ordinal);
        Assert.Contains("/Resources << >>", objects, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SVG-001/R3")]
    public void Content_PaintsEveryPathInItsOwnGraphicsState()
    {
        var (_, contents) = Write(Wrap(
            "<rect width=\"10\" height=\"20\" fill=\"red\"/>"
            + "<path d=\"M0 0 L5 5 Z\" transform=\"translate(2 3)\" fill=\"none\" stroke=\"blue\" stroke-width=\"2\" stroke-dasharray=\"3 1\"/>"
            + "<rect width=\"1\" height=\"1\" fill-rule=\"evenodd\" stroke=\"black\"/>"));

        Assert.Equal(
            "q\n1 0 0 rg\n0 0 m\n10 0 l\n10 20 l\n0 20 l\nh\nf\nQ\n"
            + "q\n1 0 0 1 2 3 cm\n0 0 1 RG\n2 w\n0 J\n0 j\n4 M\n[3 1 ] 0 d\n0 0 m\n5 5 l\nh\nS\nQ\n"
            + "q\n0 0 0 rg\n0 0 0 RG\n1 w\n0 J\n0 j\n4 M\n[] 0 d\n0 0 m\n1 0 l\n1 1 l\n0 1 l\nh\nB*\nQ\n",
            Assert.Single(contents));
    }

    [Fact]
    [Spec("SVG-001/R3")]
    public void Opacity_UsesSharedExtGStates()
    {
        var (objects, contents) = Write(Wrap(
            "<rect width=\"1\" height=\"1\" opacity=\"0.5\"/><rect width=\"2\" height=\"2\" opacity=\"0.5\"/>"));

        Assert.Contains("/ExtGState << /GS1 << /Type /ExtGState /ca 0.5 /CA 1 >> >>", objects, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(Assert.Single(contents), "/GS1 gs"));
    }

    [Fact]
    [Spec("SVG-001/R3")]
    public void GroupOpacity_IsATransparencyGroupForm()
    {
        var (objects, contents) = Write(Wrap("<g opacity=\"0.4\"><rect width=\"1\" height=\"1\"/><rect width=\"2\" height=\"2\"/></g>"));

        Assert.Contains("/Group << /S /Transparency >>", objects, StringComparison.Ordinal);
        Assert.Matches(@"/XObject << /G1 \d+ 0 R >>", objects);
        Assert.Contains("q\n/GS1 gs\n/G1 Do\nQ\n", contents);
    }

    [Fact]
    [Spec("SVG-001/R3")]
    public void Output_IsDeterministic()
    {
        var markup = Wrap("<g opacity=\"0.4\"><circle r=\"9\" stroke=\"red\"/><circle r=\"3\"/></g>");

        Assert.Equal(Pdf(SvgDocument.Parse(markup)), Pdf(SvgDocument.Parse(markup)));
    }

    [Fact]
    [Spec("SVG-001/R3")]
    public void UnreadableGraphic_WritesAnEmptyForm()
    {
        var (objects, contents) = Write("not xml");

        Assert.Contains("/BBox [0 0 0 0]", objects, StringComparison.Ordinal);
        Assert.Equal(string.Empty, Assert.Single(contents));
    }

    private static byte[] Pdf(SvgGraphic graphic)
    {
        var writer = new CosWriter();
        var form = SvgPdfWriter.Write(writer, graphic);
        var catalog = writer.WriteObject(new CosDictionary { ["Type"] = new CosName("Catalog"), ["Form"] = form });
        return writer.Finish(new CosDictionary { ["Root"] = catalog }).Bytes.ToArray();
    }

    // The file as text, and its streams inflated.
    internal static (string Objects, List<string> Contents) Write(string markup)
    {
        var bytes = Pdf(SvgDocument.Parse(markup));
        var text = Encoding.Latin1.GetString(bytes);
        var contents = new List<string>();
        foreach (Match match in StreamHeader().Matches(text))
        {
            var start = match.Index + match.Length;
            var length = int.Parse(match.Groups[1].ValueSpan, System.Globalization.CultureInfo.InvariantCulture);
            using var source = new ZLibStream(new MemoryStream(bytes, start, length), CompressionMode.Decompress);
            using var inflated = new MemoryStream();
            source.CopyTo(inflated);
            contents.Add(Encoding.ASCII.GetString(inflated.ToArray()));
        }

        return (text, contents);
    }

    [GeneratedRegex(@"/Length (\d+) >>\nstream\n")]
    private static partial Regex StreamHeader();
}
