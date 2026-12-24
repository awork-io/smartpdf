using SmartPdf.Core.Cos;
using SmartPdf.Core.Imaging;

namespace SmartPdf.Core.Content;

/// <summary>Writes an image as an image XObject, with its soft mask and color profile.</summary>
internal static class ImageXObject
{
    internal static void Write(CosWriter writer, CosIndirectReference reference, RasterImage image)
    {
        var stream = image switch
        {
            JpegImage jpeg => Jpeg(writer, jpeg),
            PngImage png => Png(writer, png),
            _ => throw new ArgumentException($"Unsupported image type {image.GetType().Name}.", nameof(image)),
        };

        writer.WriteObject(reference, stream);
    }

    // DCTDecode takes the JPEG file as it is; the writer must not compress it again.
    private static CosStream Jpeg(CosWriter writer, JpegImage jpeg)
    {
        var stream = new CosStream(jpeg.Data);
        Describe(stream.Dictionary, jpeg.Width, jpeg.Height, ColorSpace(writer, jpeg), bitsPerComponent: 8);
        if (jpeg.IsInvertedCmyk)
        {
            stream.Dictionary["Decode"] = new CosArray([.. Enumerable.Range(0, 8).Select(static i => new CosInteger(1 - (i % 2)))]);
        }

        stream.Dictionary["Filter"] = new CosName("DCTDecode");
        return stream;
    }

    private static CosStream Png(CosWriter writer, PngImage png)
    {
        var colorSpace = ColorSpace(writer, png);
        var colors = png.ColorSpace == ImageColorSpace.Rgb && png.Palette.IsEmpty ? 3 : 1;
        if (!png.Palette.IsEmpty)
        {
            colorSpace = new CosArray
            {
                new CosName("Indexed"),
                colorSpace,
                new CosInteger((png.Palette.Length / 3) - 1),
                new CosString(png.Palette.ToArray(), CosStringFormat.Hex),
            };
        }

        var stream = new CosStream(png.Data, png.IsPredicted ? CosStreamCompression.None : CosStreamCompression.Flate);
        Describe(stream.Dictionary, png.Width, png.Height, colorSpace, png.BitsPerComponent);
        if (png.IsPredicted)
        {
            // PNG's row filters are the PDF "optimum" predictor.
            stream.Dictionary["Filter"] = new CosName("FlateDecode");
            stream.Dictionary["DecodeParms"] = new CosDictionary
            {
                ["Predictor"] = new CosInteger(15),
                ["Colors"] = new CosInteger(colors),
                ["BitsPerComponent"] = new CosInteger(png.BitsPerComponent),
                ["Columns"] = new CosInteger(png.Width),
            };
        }

        if (!png.Alpha.IsEmpty)
        {
            var mask = new CosStream(png.Alpha, CosStreamCompression.Flate);
            Describe(mask.Dictionary, png.Width, png.Height, new CosName("DeviceGray"), png.AlphaBitsPerComponent);
            stream.Dictionary["SMask"] = writer.WriteObject(mask);
        }

        return stream;
    }

    private static void Describe(CosDictionary dictionary, int width, int height, CosObject colorSpace, int bitsPerComponent)
    {
        dictionary["Type"] = new CosName("XObject");
        dictionary["Subtype"] = new CosName("Image");
        dictionary["Width"] = new CosInteger(width);
        dictionary["Height"] = new CosInteger(height);
        dictionary["ColorSpace"] = colorSpace;
        dictionary["BitsPerComponent"] = new CosInteger(bitsPerComponent);
    }

    // The device color space, or ICCBased when the file carries a usable profile.
    private static CosObject ColorSpace(CosWriter writer, RasterImage image)
    {
        var (deviceName, components) = image.ColorSpace switch
        {
            ImageColorSpace.Gray => ("DeviceGray", 1),
            ImageColorSpace.Rgb => ("DeviceRGB", 3),
            _ => ("DeviceCMYK", 4),
        };
        if (image.IccProfile.IsEmpty)
        {
            return new CosName(deviceName);
        }

        var profile = new CosStream(image.IccProfile, CosStreamCompression.Flate);
        profile.Dictionary["N"] = new CosInteger(components);
        return new CosArray { new CosName("ICCBased"), writer.WriteObject(profile) };
    }
}
