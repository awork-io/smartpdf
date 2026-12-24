namespace SmartPdf.Core.Content;

/// <summary>The device color spaces vector content can be painted in.</summary>
internal enum ContentColorSpace
{
    /// <summary><c>DeviceGray</c>.</summary>
    Gray,

    /// <summary><c>DeviceRGB</c>, read as sRGB when the document has the sRGB output intent.</summary>
    Rgb,

    /// <summary><c>DeviceCMYK</c>. PDF/A only allows it with a CMYK output intent.</summary>
    Cmyk,
}
