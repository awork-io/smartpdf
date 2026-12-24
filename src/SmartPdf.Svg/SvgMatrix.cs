namespace SmartPdf.Svg;

/// <summary>
/// An affine transform, in the order of SVG <c>matrix()</c> and the PDF <c>cm</c> operator:
/// <c>x' = A·x + C·y + E</c> and <c>y' = B·x + D·y + F</c>.
/// </summary>
/// <param name="A">Horizontal scale part.</param>
/// <param name="B">Vertical shear part.</param>
/// <param name="C">Horizontal shear part.</param>
/// <param name="D">Vertical scale part.</param>
/// <param name="E">Horizontal offset.</param>
/// <param name="F">Vertical offset.</param>
public readonly record struct SvgMatrix(double A, double B, double C, double D, double E, double F)
{
    /// <summary>Gets the transform that changes nothing.</summary>
    public static SvgMatrix Identity => new(1, 0, 0, 1, 0, 0);

    /// <summary>Returns the transform that applies <paramref name="inner"/> first and then this one.</summary>
    /// <param name="inner">The transform closer to the element.</param>
    public SvgMatrix Multiply(SvgMatrix inner) => new(
        (A * inner.A) + (C * inner.B),
        (B * inner.A) + (D * inner.B),
        (A * inner.C) + (C * inner.D),
        (B * inner.C) + (D * inner.D),
        (A * inner.E) + (C * inner.F) + E,
        (B * inner.E) + (D * inner.F) + F);

    /// <summary>Transforms a point.</summary>
    /// <param name="point">The point.</param>
    public SvgPoint Apply(SvgPoint point) => new((A * point.X) + (C * point.Y) + E, (B * point.X) + (D * point.Y) + F);
}
