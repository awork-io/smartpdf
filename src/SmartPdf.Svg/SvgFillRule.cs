namespace SmartPdf.Svg;

/// <summary>Decides which areas of a self-overlapping path are inside.</summary>
public enum SvgFillRule
{
    /// <summary>The <c>nonzero</c> winding rule, the SVG default.</summary>
    NonZero,

    /// <summary>The <c>evenodd</c> rule.</summary>
    EvenOdd,
}
