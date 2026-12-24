namespace SmartPdf.Core.Imaging;

/// <summary>How stored pixels must be turned for display. The values are those of the Exif Orientation tag.</summary>
public enum ImageOrientation
{
    /// <summary>Display as stored.</summary>
    Normal = 1,

    /// <summary>Mirror left to right.</summary>
    MirrorHorizontal = 2,

    /// <summary>Rotate by 180 degrees.</summary>
    Rotate180 = 3,

    /// <summary>Mirror top to bottom.</summary>
    MirrorVertical = 4,

    /// <summary>Mirror over the diagonal from the top left.</summary>
    Transpose = 5,

    /// <summary>Rotate 90 degrees clockwise.</summary>
    Rotate90 = 6,

    /// <summary>Mirror over the diagonal from the top right.</summary>
    Transverse = 7,

    /// <summary>Rotate 90 degrees counterclockwise.</summary>
    Rotate270 = 8,
}
