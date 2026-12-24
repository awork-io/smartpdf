namespace SmartPdf.Svg;

/// <summary>What a gradient paints beyond its first and last stop.</summary>
public enum SvgSpreadMethod
{
    /// <summary>The colors of the end stops continue.</summary>
    Pad,

    /// <summary>The gradient runs back and forth.</summary>
    Reflect,

    /// <summary>The gradient starts again.</summary>
    Repeat,
}
