namespace SmartPdf.Svg;

/// <summary>What a path segment does. All SVG path commands are reduced to these four.</summary>
public enum SvgPathVerb
{
    /// <summary>Starts a new subpath at the end point.</summary>
    MoveTo,

    /// <summary>A straight line to the end point.</summary>
    LineTo,

    /// <summary>A cubic Bézier curve to the end point.</summary>
    CubicTo,

    /// <summary>A straight line back to the start of the subpath, which closes it.</summary>
    Close,
}
