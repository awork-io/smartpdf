namespace SmartPdf.Svg.Parsing;

/// <summary>
/// Collects path segments from path data and from basic shapes. Arcs and quadratic curves become cubic curves.
/// </summary>
internal sealed class SvgPathBuilder
{
    private readonly List<SvgPathSegment> _segments = [];
    private SvgPoint _start;
    private bool _open;

    internal IReadOnlyList<SvgPathSegment> Segments => _segments;

    internal SvgPoint Current { get; private set; }

    /// <summary>Gets a value indicating whether there is anything to paint.</summary>
    internal bool DrawsSomething => _segments.Exists(static segment => segment.Verb is SvgPathVerb.LineTo or SvgPathVerb.CubicTo);

    /// <summary>Gets a value indicating whether every coordinate is finite and within the supported range.</summary>
    internal bool IsInRange => _segments.TrueForAll(static segment =>
        InRange(segment.End) && InRange(segment.Control1) && InRange(segment.Control2));

    internal void MoveTo(SvgPoint point)
    {
        _segments.Add(new SvgPathSegment(SvgPathVerb.MoveTo, point));
        Current = _start = point;
        _open = true;
    }

    internal void LineTo(SvgPoint point)
    {
        Reopen();
        _segments.Add(new SvgPathSegment(SvgPathVerb.LineTo, point));
        Current = point;
    }

    internal void CubicTo(SvgPoint control1, SvgPoint control2, SvgPoint end)
    {
        Reopen();
        _segments.Add(new SvgPathSegment(SvgPathVerb.CubicTo, end, control1, control2));
        Current = end;
    }

    internal void QuadraticTo(SvgPoint control, SvgPoint end)
    {
        var start = Current;
        CubicTo(
            new SvgPoint(start.X + ((control.X - start.X) * 2 / 3), start.Y + ((control.Y - start.Y) * 2 / 3)),
            new SvgPoint(end.X + ((control.X - end.X) * 2 / 3), end.Y + ((control.Y - end.Y) * 2 / 3)),
            end);
    }

    internal void Close()
    {
        if (_open)
        {
            _segments.Add(new SvgPathSegment(SvgPathVerb.Close, _start));
            Current = _start;
            _open = false;
        }
    }

    /// <summary>Adds an elliptical arc from the current point (SVG 1.1, appendix F.6).</summary>
    internal void ArcTo(double radiusX, double radiusY, double rotation, bool largeArc, bool sweep, SvgPoint end)
    {
        var start = Current;
        if (start == end)
        {
            return;
        }

        var (rx, ry) = (Math.Abs(radiusX), Math.Abs(radiusY));
        if (rx < 1e-9 || ry < 1e-9)
        {
            LineTo(end);
            return;
        }

        var (sin, cos) = Math.SinCos(double.DegreesToRadians(rotation % 360));
        var (halfX, halfY) = ((start.X - end.X) / 2, (start.Y - end.Y) / 2);
        var x = (cos * halfX) + (sin * halfY);
        var y = (cos * halfY) - (sin * halfX);

        // Radii too small to reach the end point are scaled up.
        var lambda = (x * x / (rx * rx)) + (y * y / (ry * ry));
        if (lambda > 1)
        {
            (rx, ry) = (rx * Math.Sqrt(lambda), ry * Math.Sqrt(lambda));
        }

        var denominator = (rx * rx * y * y) + (ry * ry * x * x);
        var factor = Math.Sqrt(Math.Max(0, ((rx * rx * ry * ry) - denominator) / denominator));
        if (largeArc == sweep)
        {
            factor = -factor;
        }

        var centerX = factor * rx * y / ry;
        var centerY = -factor * ry * x / rx;
        var center = new SvgPoint(
            (cos * centerX) - (sin * centerY) + ((start.X + end.X) / 2),
            (sin * centerX) + (cos * centerY) + ((start.Y + end.Y) / 2));

        var from = Math.Atan2((y - centerY) / ry, (x - centerX) / rx);
        var delta = Math.Atan2((-y - centerY) / ry, (-x - centerX) / rx) - from;
        if (sweep && delta < 0)
        {
            delta += Math.Tau;
        }
        else if (!sweep && delta > 0)
        {
            delta -= Math.Tau;
        }

        Arc(center, rx, ry, sin, cos, from, delta, end);
    }

    /// <summary>Adds a whole ellipse, clockwise on screen, starting at its rightmost point.</summary>
    internal void Ellipse(double centerX, double centerY, double radiusX, double radiusY)
    {
        var start = new SvgPoint(centerX + radiusX, centerY);
        MoveTo(start);
        Arc(new SvgPoint(centerX, centerY), radiusX, radiusY, sin: 0, cos: 1, from: 0, delta: Math.Tau, start);
        Close();
    }

    /// <summary>Adds a rectangle, with elliptical corners when both radii are positive.</summary>
    internal void Rectangle(double x, double y, double width, double height, double radiusX, double radiusY)
    {
        var (right, bottom) = (x + width, y + height);
        if (radiusX <= 0 || radiusY <= 0)
        {
            MoveTo(new SvgPoint(x, y));
            LineTo(new SvgPoint(right, y));
            LineTo(new SvgPoint(right, bottom));
            LineTo(new SvgPoint(x, bottom));
            Close();
            return;
        }

        var (rx, ry) = (Math.Min(radiusX, width / 2), Math.Min(radiusY, height / 2));
        MoveTo(new SvgPoint(x + rx, y));
        LineTo(new SvgPoint(right - rx, y));
        ArcTo(rx, ry, 0, largeArc: false, sweep: true, new SvgPoint(right, y + ry));
        LineTo(new SvgPoint(right, bottom - ry));
        ArcTo(rx, ry, 0, largeArc: false, sweep: true, new SvgPoint(right - rx, bottom));
        LineTo(new SvgPoint(x + rx, bottom));
        ArcTo(rx, ry, 0, largeArc: false, sweep: true, new SvgPoint(x, bottom - ry));
        LineTo(new SvgPoint(x, y + ry));
        ArcTo(rx, ry, 0, largeArc: false, sweep: true, new SvgPoint(x + rx, y));
        Close();
    }

    private static bool InRange(SvgPoint point) =>
        Math.Abs(point.X) <= SvgNumberScanner.Limit && Math.Abs(point.Y) <= SvgNumberScanner.Limit;

    // One cubic curve per quarter turn at most.
    private void Arc(SvgPoint center, double rx, double ry, double sin, double cos, double from, double delta, SvgPoint end)
    {
        var count = Math.Max(1, (int)Math.Ceiling((Math.Abs(delta) / (Math.PI / 2)) - 1e-9));
        var step = delta / count;
        var handle = 4.0 / 3 * Math.Tan(step / 4);
        for (var i = 0; i < count; i++)
        {
            var (sin1, cos1) = Math.SinCos(from + (i * step));
            var (sin2, cos2) = Math.SinCos(from + ((i + 1) * step));
            CubicTo(
                Point(cos1 - (handle * sin1), sin1 + (handle * cos1)),
                Point(cos2 + (handle * sin2), sin2 - (handle * cos2)),
                i == count - 1 ? end : Point(cos2, sin2));
        }

        // A point of the unit circle, stretched, rotated and moved onto the ellipse.
        SvgPoint Point(double unitX, double unitY) => new(
            center.X + (cos * rx * unitX) - (sin * ry * unitY),
            center.Y + (sin * rx * unitX) + (cos * ry * unitY));
    }

    // Drawing after "Z" continues from the start of the closed subpath, as a new subpath.
    private void Reopen()
    {
        if (!_open)
        {
            MoveTo(Current);
        }
    }
}
