namespace SmartPdf.Svg;

/// <summary>The shape of line ends. The values match the PDF <c>J</c> operator.</summary>
public enum SvgLineCap
{
    /// <summary>The line stops at its end point.</summary>
    Butt = 0,

    /// <summary>A half circle past the end point.</summary>
    Round = 1,

    /// <summary>Half a square past the end point.</summary>
    Square = 2,
}
