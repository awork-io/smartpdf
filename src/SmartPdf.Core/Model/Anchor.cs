namespace SmartPdf.Core.Model;

/// <summary>
/// The point of the frame and the same point of a <see cref="Positioned"/> block that meet when its offsets are zero.
/// </summary>
public enum Anchor
{
    /// <summary>The top left corners.</summary>
    TopLeft,

    /// <summary>The top right corners.</summary>
    TopRight,

    /// <summary>The bottom left corners.</summary>
    BottomLeft,

    /// <summary>The bottom right corners.</summary>
    BottomRight,

    /// <summary>The centres.</summary>
    Center,
}
