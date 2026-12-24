namespace SmartPdf.Svg;

/// <summary>The shape of corners. The values match the PDF <c>j</c> operator.</summary>
public enum SvgLineJoin
{
    /// <summary>A sharp corner, cut off beyond the miter limit.</summary>
    Miter = 0,

    /// <summary>A rounded corner.</summary>
    Round = 1,

    /// <summary>A flattened corner.</summary>
    Bevel = 2,
}
