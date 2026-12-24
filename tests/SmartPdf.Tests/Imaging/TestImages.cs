using SmartPdf.Core.Imaging;

namespace SmartPdf.Tests.Imaging;

/// <summary>Parses test image files that are expected to be valid.</summary>
internal static class TestImages
{
    internal static JpegImage Jpeg(byte[] data) =>
        JpegImage.TryParse(data, out var image, out var error) ? image : throw new InvalidOperationException(error);

    internal static PngImage Png(byte[] data) =>
        PngImage.TryParse(data, out var image, out var error) ? image : throw new InvalidOperationException(error);
}
