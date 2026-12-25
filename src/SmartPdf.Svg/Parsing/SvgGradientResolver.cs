using System.Xml.Linq;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Parsing;

/// <summary>Reads gradient elements and applies them to paths.</summary>
/// <param name="ids">The elements of the document by id.</param>
/// <param name="diagnostics">Where problems are reported.</param>
/// <param name="properties">Reads the presentation properties of an element.</param>
/// <param name="viewWidth">What horizontal percentages refer to in user space.</param>
/// <param name="viewHeight">What vertical percentages refer to in user space.</param>
internal sealed class SvgGradientResolver(
    IReadOnlyDictionary<string, XElement> ids,
    SvgDiagnosticCollector diagnostics,
    Func<XElement, string, Dictionary<string, string>> properties,
    double viewWidth,
    double viewHeight)
{
    private const int MaximumStops = 1024;
    private const int MaximumPeriods = 512;
    private const int MaximumReferences = 16;
    private const int MaximumAncestors = 64;

    // A focus on or outside the circle is moved just inside it (SVG 1.1 §13.2.3).
    private const double MaximumFocus = 0.999;

    private readonly Dictionary<XElement, SvgGradientDefinition?> _definitions = [];
    private readonly Dictionary<XElement, NodeList<SvgGradientStop>> _stops = [];
    private readonly Dictionary<XElement, string> _paths = [];

    internal static bool IsGradient(XElement element) => element.Name.LocalName is "linearGradient" or "radialGradient";

    /// <summary>The first stop of a gradient, for what cannot be filled with it, or <see langword="null"/>.</summary>
    internal SvgGradientStop? FirstStop(XElement element)
    {
        if (!_definitions.TryGetValue(element, out var definition))
        {
            definition = Read(element);
            _definitions.Add(element, definition);
        }

        return definition is { Stops.Count: > 0 } ? definition.Stops[0] : null;
    }

    /// <summary>Applies a gradient to a path.</summary>
    /// <param name="element">The <c>linearGradient</c> or <c>radialGradient</c>.</param>
    /// <param name="segments">The path.</param>
    /// <param name="opacity">The <c>fill-opacity</c>, above 0.</param>
    /// <param name="rule">The fill rule.</param>
    /// <param name="fill">The fill, or <see langword="null"/> when the gradient paints nothing.</param>
    /// <returns><see langword="false"/> when the gradient cannot be used and the fallback paint applies.</returns>
    internal bool TryFill(
        XElement element,
        IReadOnlyList<SvgPathSegment> segments,
        double opacity,
        SvgFillRule rule,
        out SvgFill? fill)
    {
        fill = null;
        if (!_definitions.TryGetValue(element, out var definition))
        {
            definition = Read(element);
            _definitions.Add(element, definition);
        }

        if (definition is null)
        {
            return false;
        }

        // Without stops nothing is painted; one stop, or a gradient of no length, is a solid color.
        var stops = definition.Stops;
        if (stops.Count == 0)
        {
            return true;
        }

        var degenerate = definition.IsRadial ? definition.Radius == 0 : definition.From == definition.To;
        if (stops.Count == 1 || degenerate)
        {
            var last = stops[^1];
            fill = last.Opacity > 0 ? new SvgFill(last.Color, opacity * last.Opacity, rule) : null;
            return true;
        }

        var bounds = SvgBounds.Of(segments);
        var transform = definition.Transform;
        if (!definition.UserSpace)
        {
            if (!(bounds.Width > 0 && bounds.Height > 0))
            {
                return false;
            }

            transform = new SvgMatrix(bounds.Width, 0, 0, bounds.Height, bounds.MinX, bounds.MinY).Multiply(transform);
        }

        var determinant = (transform.A * transform.D) - (transform.B * transform.C);
        if (!(Math.Abs(determinant) >= 1e-12))
        {
            return false;
        }

        var inverse = new SvgMatrix(
            transform.D / determinant,
            -transform.B / determinant,
            -transform.C / determinant,
            transform.A / determinant,
            ((transform.C * transform.F) - (transform.D * transform.E)) / determinant,
            ((transform.B * transform.E) - (transform.A * transform.F)) / determinant);
        var area = bounds.Transform(inverse);
        if (!IsInRange(transform.A, transform.B, transform.C, transform.D, transform.E, transform.F)
            || !IsInRange(area.MinX, area.MinY, area.MaxX, area.MaxY))
        {
            return false;
        }

        SvgGradient gradient = definition.IsRadial
            ? new SvgRadialGradient(definition.To, definition.Radius, definition.From, stops, definition.Spread, transform)
            : new SvgLinearGradient(definition.From, definition.To, stops, definition.Spread, transform);
        var (first, lastPeriod) = Periods(gradient, area, ElementPath(element));
        fill = new SvgFill(stops[0].Color, opacity, rule)
        {
            Gradient = gradient with { Area = area, FirstPeriod = first, LastPeriod = lastPeriod },
        };
        return true;
    }

    // PDF shadings can only pad, so repeat and reflect need to know how often the gradient fits into the path.
    private (int First, int Last) Periods(SvgGradient gradient, SvgBounds area, string path)
    {
        if (gradient.SpreadMethod == SvgSpreadMethod.Pad)
        {
            return (0, 1);
        }

        var (low, high) = (double.PositiveInfinity, double.NegativeInfinity);
        foreach (var corner in area.Corners)
        {
            var t = gradient is SvgLinearGradient linear ? Along(linear, corner) : Out((SvgRadialGradient)gradient, corner);
            (low, high) = (Math.Min(low, t), Math.Max(high, t));
        }

        // Radial gradients have no negative side.
        var first = gradient is SvgLinearGradient ? Math.Floor(low) : 0;
        var last = Math.Max(Math.Ceiling(high), first + 1);
        if (!(last - first <= MaximumPeriods && Math.Abs(first) <= int.MaxValue / 2))
        {
            diagnostics.Warning(
                SvgDiagnosticCollector.InvalidValue,
                path,
                $"The gradient repeats more than {MaximumPeriods} times; the end color continues from there.",
                "Use a longer gradient.");
            first = Math.Clamp(double.IsNaN(first) ? 0 : first, -MaximumPeriods, MaximumPeriods);
            last = first + MaximumPeriods;
        }

        return ((int)first, (int)last);
    }

    // The offset of the line through the point, perpendicular to the gradient.
    private static double Along(SvgLinearGradient gradient, SvgPoint point)
    {
        var (dx, dy) = (gradient.End.X - gradient.Start.X, gradient.End.Y - gradient.Start.Y);
        return (((point.X - gradient.Start.X) * dx) + ((point.Y - gradient.Start.Y) * dy)) / ((dx * dx) + (dy * dy));
    }

    // The offset of the circle through the point: the t with |point - focus - t·d| = t·r, where d = center - focus.
    private static double Out(SvgRadialGradient gradient, SvgPoint point)
    {
        var (dx, dy) = (gradient.Center.X - gradient.Focus.X, gradient.Center.Y - gradient.Focus.Y);
        var (x, y) = (point.X - gradient.Focus.X, point.Y - gradient.Focus.Y);
        var a = (gradient.Radius * gradient.Radius) - (dx * dx) - (dy * dy);
        var dot = (x * dx) + (y * dy);
        return (Math.Sqrt((dot * dot) + (a * ((x * x) + (y * y)))) - dot) / a;
    }

    private static bool IsInRange(params ReadOnlySpan<double> values)
    {
        foreach (var value in values)
        {
            if (!(Math.Abs(value) <= SvgNumberScanner.Limit))
            {
                return false;
            }
        }

        return true;
    }

    // Attributes and stops an element does not have come from the gradient its href names.
    private SvgGradientDefinition? Read(XElement element)
    {
        List<XElement> chain = [element];
        while (Reference(chain[^1]) is { } href)
        {
            if (chain.Count > MaximumReferences || !href.StartsWith('#') || !ids.TryGetValue(href[1..], out var next)
                || !IsGradient(next) || chain.Contains(next))
            {
                diagnostics.Warning(
                    SvgDiagnosticCollector.BrokenReference,
                    ElementPath(chain[^1]),
                    $"The gradient cannot inherit from \"{href}\".",
                    "Reference another gradient of this document as \"#id\", without cycles.");
                break;
            }

            chain.Add(next);
        }

        var path = ElementPath(element);
        var radial = element.Name.LocalName == "radialGradient";
        var userSpace = Keyword(chain, "gradientUnits", ["objectBoundingBox", "userSpaceOnUse"], path) == 1;
        var spread = (SvgSpreadMethod)Keyword(chain, "spreadMethod", ["pad", "reflect", "repeat"], path);
        var transform = SvgMatrix.Identity;
        if (Attribute(chain, "gradientTransform") is { } text && !SvgTransformParser.TryParse(text, out transform))
        {
            Invalid(path, "gradientTransform", text);
            transform = SvgMatrix.Identity;
        }

        var (width, height) = userSpace ? (viewWidth, viewHeight) : (1.0, 1.0);
        var diagonal = Math.Sqrt(((width * width) + (height * height)) / 2);
        var stops = chain.Select(Stops).FirstOrDefault(static own => own.Count > 0) ?? [];

        if (!radial)
        {
            var from = new SvgPoint(Coordinate("x1", width, 0), Coordinate("y1", height, 0));
            var to = new SvgPoint(Coordinate("x2", width, width), Coordinate("y2", height, 0));
            return new SvgGradientDefinition(false, userSpace, from, to, 0, transform, spread, stops);
        }

        var center = new SvgPoint(Coordinate("cx", width, width / 2), Coordinate("cy", height, height / 2));
        var radius = Coordinate("r", diagonal, diagonal / 2);
        var focus = new SvgPoint(Coordinate("fx", width, center.X), Coordinate("fy", height, center.Y));
        if (radius < 0)
        {
            Invalid(path, "r", Attribute(chain, "r")!);
            return null;
        }

        if (Attribute(chain, "fr") is { } focalRadius && Coordinate("fr", diagonal, 0) != 0)
        {
            diagnostics.Warning(SvgDiagnosticCollector.DroppedFeature, path, $"fr \"{focalRadius}\" is not supported; 0 is used.", "Remove fr.");
        }

        var (dx, dy) = (focus.X - center.X, focus.Y - center.Y);
        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        if (distance > radius * MaximumFocus && radius > 0)
        {
            var scale = radius * MaximumFocus / distance;
            focus = new SvgPoint(center.X + (dx * scale), center.Y + (dy * scale));
        }

        return new SvgGradientDefinition(true, userSpace, focus, center, radius, transform, spread, stops);

        double Coordinate(string name, double percentOf, double fallback)
        {
            if (Attribute(chain, name) is not { } value)
            {
                return fallback;
            }

            if (SvgValueParser.TryLength(value, percentOf, out var length))
            {
                return length;
            }

            Invalid(path, name, value);
            return fallback;
        }
    }

    private static string? Reference(XElement element) =>
        (string?)element.Attribute("href") ?? (string?)element.Attribute(XName.Get("href", "http://www.w3.org/1999/xlink"));

    private static string? Attribute(List<XElement> chain, string name) =>
        chain.Select(element => ((string?)element.Attribute(name))?.Trim()).FirstOrDefault(static value => value is not null);

    // The position of the value among the keywords; the first one is the default.
    private int Keyword(List<XElement> chain, string name, ReadOnlySpan<string> keywords, string path)
    {
        if (Attribute(chain, name) is not { } value)
        {
            return 0;
        }

        var index = keywords.IndexOf(value);
        if (index >= 0)
        {
            return index;
        }

        Invalid(path, name, value);
        return 0;
    }

    private NodeList<SvgGradientStop> Stops(XElement gradient)
    {
        if (_stops.TryGetValue(gradient, out var known))
        {
            return known;
        }

        List<SvgGradientStop> stops = [];
        var offset = 0.0;
        var index = 0;
        Color? inherited = null;
        var gradientPath = ElementPath(gradient);
        foreach (var element in gradient.Elements().Where(static child => child.Name.LocalName == "stop"))
        {
            var path = $"{gradientPath}/stop[{++index}]";
            if (index > MaximumStops)
            {
                diagnostics.Warning(SvgDiagnosticCollector.InvalidValue, path, $"Only {MaximumStops} stops are read.", "Use fewer stops.");
                break;
            }

            var own = properties(element, path);

            // Offsets never go back: a smaller one counts as the one before.
            if (own.TryGetValue("offset", out var text))
            {
                if (SvgValueParser.TryOpacity(text, out var value))
                {
                    offset = Math.Max(offset, value);
                }
                else
                {
                    Invalid(path, "offset", text);
                }
            }

            var color = Color.Black;
            if (own.TryGetValue("stop-color", out var paint))
            {
                if (!paint.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
                {
                    if (!SvgValueParser.TryColor(paint, out color))
                    {
                        Invalid(path, "stop-color", paint);
                        color = Color.Black;
                    }
                }
                else if (!own.TryGetValue("color", out var current) || !SvgValueParser.TryColor(current, out color))
                {
                    // The color property inherits along the document tree, not from the shape that uses the gradient.
                    inherited ??= InheritedColor(gradient, path);
                    color = inherited.Value;
                }
            }

            var opacity = 1.0;
            if (own.TryGetValue("stop-opacity", out var alpha) && !SvgValueParser.TryOpacity(alpha, out opacity))
            {
                Invalid(path, "stop-opacity", alpha);
                opacity = 1;
            }

            stops.Add(new SvgGradientStop(offset, Color.Rgb(color.R, color.G, color.B), opacity * color.A / 255));
        }

        NodeList<SvgGradientStop> result = [.. stops];
        _stops.Add(gradient, result);
        return result;
    }

    private Color InheritedColor(XElement gradient, string path)
    {
        foreach (var element in gradient.AncestorsAndSelf().Take(MaximumAncestors))
        {
            if (properties(element, path).TryGetValue("color", out var value) && SvgValueParser.TryColor(value, out var color))
            {
                return color;
            }
        }

        return Color.Black;
    }

    // All siblings are numbered at once: counting the ones before each element would be quadratic.
    private string ElementPath(XElement element)
    {
        if (_paths.TryGetValue(element, out var known))
        {
            return known;
        }

        if (element.Parent is not { } parent)
        {
            return "/svg";
        }

        var prefix = element.Ancestors().Take(MaximumAncestors + 1).Count() > MaximumAncestors ? "/svg/…" : ElementPath(parent);
        var counts = new Dictionary<XName, int>();
        foreach (var sibling in parent.Elements())
        {
            var index = counts.GetValueOrDefault(sibling.Name) + 1;
            counts[sibling.Name] = index;
            _paths[sibling] = $"{prefix}/{sibling.Name.LocalName}[{index}]";
        }

        return _paths[element];
    }

    private void Invalid(string path, string name, string value)
    {
        var shown = value.Length > 40 ? value[..40] + "…" : value;
        diagnostics.Warning(SvgDiagnosticCollector.InvalidValue, path, $"{name} \"{shown}\" is invalid and ignored.", $"Use a valid {name} value.");
    }
}
