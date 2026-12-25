namespace SmartPdf.Svg.Parsing;

/// <summary>An axis-aligned rectangle.</summary>
internal readonly record struct SvgBounds(double MinX, double MinY, double MaxX, double MaxY)
{
    internal static SvgBounds Empty => new(
        double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);

    internal double Width => MaxX - MinX;

    internal double Height => MaxY - MinY;

    internal IEnumerable<SvgPoint> Corners => [new(MinX, MinY), new(MaxX, MinY), new(MaxX, MaxY), new(MinX, MaxY)];

    /// <summary>The tight box of the drawn segments: the SVG geometry bounding box.</summary>
    internal static SvgBounds Of(IReadOnlyList<SvgPathSegment> segments) => Of(segments, SvgMatrix.Identity);

    /// <summary>The tight box of the drawn segments after a transform.</summary>
    internal static SvgBounds Of(IReadOnlyList<SvgPathSegment> segments, SvgMatrix transform)
    {
        var bounds = Empty;
        var current = default(SvgPoint);
        foreach (var own in segments)
        {
            // A transformed Bézier curve is the curve of the transformed points.
            var segment = new SvgPathSegment(own.Verb, transform.Apply(own.End), transform.Apply(own.Control1), transform.Apply(own.Control2));
            if (segment.Verb is SvgPathVerb.LineTo or SvgPathVerb.CubicTo)
            {
                bounds = bounds.With(current).With(segment.End);
                if (segment.Verb == SvgPathVerb.CubicTo)
                {
                    bounds = bounds.WithExtremes(current, segment);
                }
            }

            current = segment.End;
        }

        return bounds;
    }

    /// <summary>The box around this one and another.</summary>
    internal SvgBounds Union(SvgBounds other) => new(
        Math.Min(MinX, other.MinX), Math.Min(MinY, other.MinY), Math.Max(MaxX, other.MaxX), Math.Max(MaxY, other.MaxY));

    /// <summary>The box around this one after a transform.</summary>
    internal SvgBounds Transform(SvgMatrix matrix) =>
        Corners.Aggregate(Empty, (bounds, corner) => bounds.With(matrix.Apply(corner)));

    private SvgBounds With(SvgPoint point) =>
        new(Math.Min(MinX, point.X), Math.Min(MinY, point.Y), Math.Max(MaxX, point.X), Math.Max(MaxY, point.Y));

    // A curve reaches furthest where its derivative is zero; the control points may lie outside of it.
    private SvgBounds WithExtremes(SvgPoint start, SvgPathSegment curve)
    {
        var bounds = this;
        Span<double> roots = stackalloc double[4];
        var count = Roots(start.X, curve.Control1.X, curve.Control2.X, curve.End.X, roots);
        count += Roots(start.Y, curve.Control1.Y, curve.Control2.Y, curve.End.Y, roots[count..]);
        foreach (var t in roots[..count])
        {
            var u = 1 - t;
            var (a, b, c, d) = (u * u * u, 3 * u * u * t, 3 * u * t * t, t * t * t);
            bounds = bounds.With(new SvgPoint(
                (a * start.X) + (b * curve.Control1.X) + (c * curve.Control2.X) + (d * curve.End.X),
                (a * start.Y) + (b * curve.Control1.Y) + (c * curve.Control2.Y) + (d * curve.End.Y)));
        }

        return bounds;
    }

    // The parameters in (0, 1) where one coordinate of a cubic Bézier curve turns around.
    private static int Roots(double p0, double p1, double p2, double p3, Span<double> roots)
    {
        var a = -p0 + (3 * p1) - (3 * p2) + p3;
        var b = 2 * (p0 - (2 * p1) + p2);
        var c = p1 - p0;
        var count = 0;
        if (Math.Abs(a) < 1e-12)
        {
            if (Math.Abs(b) > 1e-12)
            {
                Keep(-c / b, roots, ref count);
            }
        }
        else if ((b * b) - (4 * a * c) is >= 0 and var discriminant)
        {
            Keep((-b + Math.Sqrt(discriminant)) / (2 * a), roots, ref count);
            Keep((-b - Math.Sqrt(discriminant)) / (2 * a), roots, ref count);
        }

        return count;
    }

    private static void Keep(double t, Span<double> roots, ref int count)
    {
        if (t is > 0 and < 1)
        {
            roots[count++] = t;
        }
    }
}
