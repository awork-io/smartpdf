namespace SmartPdf.Core.Imaging;

/// <summary>The color model of an image's samples.</summary>
public enum ImageColorSpace
{
    /// <summary>One gray component.</summary>
    Gray,

    /// <summary>Red, green and blue. Includes JPEG YCbCr, which decoders convert.</summary>
    Rgb,

    /// <summary>Cyan, magenta, yellow and black. Includes JPEG YCCK, which decoders convert.</summary>
    Cmyk,
}
