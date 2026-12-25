using System.Globalization;
using System.Text;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>Renders a page with <c>mutool draw</c> and reads the pixels back.</summary>
internal sealed class MuPdf
{
    private readonly byte[] _pixels;
    private readonly int _width;
    private readonly int _height;

    private MuPdf(byte[] pixels, int width, int height)
    {
        _pixels = pixels;
        _width = width;
        _height = height;
    }

    /// <summary>
    /// Renders a page, the first one by default, at 72 dpi, one pixel per point. Any warning fails the test. <c>-N</c> turns colour
    /// management off, because Ubuntu builds MuPDF without it and warns about every ICC profile.
    /// </summary>
    internal static MuPdf Render(CosRevision revision, int number = 1)
    {
        MuPdf? page = null;
        PdfValidators.WithFile(revision, path =>
        {
            var image = path + ".ppm";
            try
            {
                var (exitCode, output, error) = ValidatorToolchain.Run(
                    PdfValidators.Tool("mutool"), "draw", "-q", "-N", "-o", image, "-r", "72", "-c", "rgb", path, number.ToString(CultureInfo.InvariantCulture));
                Assert.True(exitCode == 0 && error.Length == 0, output + error);
                page = Read(File.ReadAllBytes(image));
            }
            finally
            {
                File.Delete(image);
            }
        });

        return page!;
    }

    /// <summary>How many pixels differ visibly from another page of the same size.</summary>
    internal int DifferenceTo(MuPdf other)
    {
        Assert.Equal((other._width, other._height), (_width, _height));
        var count = 0;
        for (var i = 0; i < _pixels.Length; i += 3)
        {
            if (Math.Abs(_pixels[i] - other._pixels[i]) > 16
                || Math.Abs(_pixels[i + 1] - other._pixels[i + 1]) > 16
                || Math.Abs(_pixels[i + 2] - other._pixels[i + 2]) > 16)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Gets the colour at a point in PDF coordinates (origin at the lower left).</summary>
    internal (int Red, int Green, int Blue) At(double x, double y)
    {
        var offset = (((_height - 1 - (int)y) * _width) + (int)x) * 3;
        return (_pixels[offset], _pixels[offset + 1], _pixels[offset + 2]);
    }

    // A binary PPM: "P6", "width height" and "255" on lines of their own, then three bytes per pixel.
    private static MuPdf Read(byte[] ppm)
    {
        var start = 0;
        string Line()
        {
            var end = Array.IndexOf(ppm, (byte)'\n', start);
            var line = Encoding.ASCII.GetString(ppm, start, end - start);
            start = end + 1;
            return line;
        }

        Assert.Equal("P6", Line());
        var size = Line().Split(' ').Select(static part => int.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal("255", Line());
        return new MuPdf(ppm[start..], size[0], size[1]);
    }
}
