namespace SmartPdf.Core.Layout;

/// <summary>A PDF transformation matrix: (x, y) goes to (Ax + Cy + E, Bx + Dy + F).</summary>
internal readonly record struct TransformMatrix(double A, double B, double C, double D, double E, double F)
{
    /// <summary>Turns clockwise around a point, in PDF coordinates, where y goes up.</summary>
    internal static TransformMatrix Clockwise(double degrees, double x, double y)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        return new TransformMatrix(cos, -sin, sin, cos, x - (cos * x) - (sin * y), y + (sin * x) - (cos * y));
    }

    /// <summary>This matrix followed by <paramref name="outer"/>.</summary>
    internal TransformMatrix Then(TransformMatrix outer) => new(
        (outer.A * A) + (outer.C * B),
        (outer.B * A) + (outer.D * B),
        (outer.A * C) + (outer.C * D),
        (outer.B * C) + (outer.D * D),
        (outer.A * E) + (outer.C * F) + outer.E,
        (outer.B * E) + (outer.D * F) + outer.F);

    /// <summary>The upright rectangle around a transformed one, with Y at its bottom edge.</summary>
    internal LayoutRect Around(LayoutRect rect)
    {
        var (right, top) = (rect.X + rect.Width, rect.Y + rect.Height);
        Span<double> xs = [X(rect.X, rect.Y), X(right, rect.Y), X(rect.X, top), X(right, top)];
        Span<double> ys = [Y(rect.X, rect.Y), Y(right, rect.Y), Y(rect.X, top), Y(right, top)];
        var (left, bottom) = (Math.Min(Math.Min(xs[0], xs[1]), Math.Min(xs[2], xs[3])), Math.Min(Math.Min(ys[0], ys[1]), Math.Min(ys[2], ys[3])));
        return new LayoutRect
        {
            X = left,
            Y = bottom,
            Width = Math.Max(Math.Max(xs[0], xs[1]), Math.Max(xs[2], xs[3])) - left,
            Height = Math.Max(Math.Max(ys[0], ys[1]), Math.Max(ys[2], ys[3])) - bottom,
        };
    }

    private double X(double x, double y) => (A * x) + (C * y) + E;

    private double Y(double x, double y) => (B * x) + (D * y) + F;
}
