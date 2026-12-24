namespace SmartPdf.Core.Imaging;

/// <summary>What JPEG and PNG images have in common.</summary>
public abstract class RasterImage
{
    /// <summary>Creates the shared part of an image.</summary>
    /// <param name="width">Stored width in pixels.</param>
    /// <param name="height">Stored height in pixels.</param>
    /// <param name="colorSpace">Color model of the samples.</param>
    /// <param name="embeddedProfile">The ICC profile the file carries; empty if it cannot be read, null if there is none.</param>
    /// <param name="orientation">How to turn the stored pixels.</param>
    private protected RasterImage(
        int width,
        int height,
        ImageColorSpace colorSpace,
        ReadOnlyMemory<byte>? embeddedProfile,
        ImageOrientation orientation)
    {
        Width = width;
        Height = height;
        ColorSpace = colorSpace;
        Orientation = orientation;

        if (embeddedProfile is { } profile)
        {
            if (IccProfileHeader.Matches(profile.Span, colorSpace))
            {
                IccProfile = profile;
            }
            else
            {
                HasIgnoredIccProfile = true;
            }
        }
    }

    /// <summary>Gets the stored width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the stored height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the color model of the samples.</summary>
    public ImageColorSpace ColorSpace { get; }

    /// <summary>Gets the ICC profile of the samples, or an empty value.</summary>
    public ReadOnlyMemory<byte> IccProfile { get; }

    /// <summary>Gets whether the file had an ICC profile that is damaged, too new or for another color model.</summary>
    public bool HasIgnoredIccProfile { get; }

    /// <summary>Gets how the stored pixels must be turned for display.</summary>
    public ImageOrientation Orientation { get; }

    /// <summary>Gets the width in pixels after <see cref="Orientation"/> is applied.</summary>
    public int DisplayWidth => Orientation >= ImageOrientation.Transpose ? Height : Width;

    /// <summary>Gets the height in pixels after <see cref="Orientation"/> is applied.</summary>
    public int DisplayHeight => Orientation >= ImageOrientation.Transpose ? Width : Height;
}
