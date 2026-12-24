using SmartPdf.Core.Cos;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Writing;

/// <summary>
/// Builds axial and radial shadings and their functions. Equal functions are written once per graphic.
/// </summary>
/// <param name="writer">The writer of the PDF file.</param>
internal sealed class SvgShadings(CosWriter writer)
{
    // Stops closer together than this make a hard edge.
    private const double MinimumStep = 1e-6;

    private readonly Dictionary<(NodeList<SvgGradientStop> Stops, bool Alpha), CosIndirectReference> _ramps = [];
    private readonly Dictionary<(CosIndirectReference Ramp, int First, int Last, bool Reflect), CosIndirectReference> _spreads = [];

    /// <summary>The opacity all stops share, or <see langword="null"/> when a soft mask is needed.</summary>
    internal static double? UniformOpacity(NodeList<SvgGradientStop> stops)
    {
        var first = stops[0].Opacity;
        return stops.All(stop => Math.Abs(stop.Opacity - first) < 1e-4) ? first : null;
    }

    /// <summary>The shading of the stop colors, or with <paramref name="alpha"/> of the stop opacities in gray.</summary>
    internal CosDictionary Shading(SvgGradient gradient, bool alpha)
    {
        var (first, last) = (gradient.FirstPeriod, gradient.LastPeriod);
        var function = Ramp(gradient.Stops, alpha);
        if (gradient.SpreadMethod != SvgSpreadMethod.Pad)
        {
            function = Spread(function, first, last, gradient.SpreadMethod == SvgSpreadMethod.Reflect);
        }

        CosArray coordinates;
        int type;
        if (gradient is SvgLinearGradient linear)
        {
            var (dx, dy) = (linear.End.X - linear.Start.X, linear.End.Y - linear.Start.Y);
            type = 2;
            coordinates = Reals(
                linear.Start.X + (first * dx),
                linear.Start.Y + (first * dy),
                linear.Start.X + (last * dx),
                linear.Start.Y + (last * dy));
        }
        else
        {
            var radial = (SvgRadialGradient)gradient;
            var (focus, center) = (radial.Focus, radial.Center);
            type = 3;
            coordinates = Reals(
                focus.X,
                focus.Y,
                0,
                focus.X + (last * (center.X - focus.X)),
                focus.Y + (last * (center.Y - focus.Y)),
                last * radial.Radius);
        }

        return new CosDictionary
        {
            ["ShadingType"] = new CosInteger(type),
            ["ColorSpace"] = new CosName(alpha ? "DeviceGray" : "DeviceRGB"),
            ["Coords"] = coordinates,
            ["Domain"] = new CosArray { new CosInteger(first), new CosInteger(last) },
            ["Function"] = function,
            ["Extend"] = new CosArray { CosBoolean.True, CosBoolean.True },
        };
    }

    // The stops over the offsets 0 to 1: one exponential function per step, stitched together.
    private CosIndirectReference Ramp(NodeList<SvgGradientStop> stops, bool alpha)
    {
        if (_ramps.TryGetValue((stops, alpha), out var known))
        {
            return known;
        }

        List<(double End, SvgGradientStop From, SvgGradientStop To)> steps = [];
        var previous = 0.0;
        for (var i = 0; i <= stops.Count; i++)
        {
            // Before the first and after the last stop the color stays the same.
            var from = stops[Math.Max(i - 1, 0)];
            var to = stops[Math.Min(i, stops.Count - 1)];
            var end = i < stops.Count ? stops[i].Offset : 1;
            if (end - previous >= MinimumStep)
            {
                steps.Add((end, from, to));
                previous = end;
            }
        }

        var functions = steps.Select(step => Exponential(step.From, step.To, alpha)).ToArray();
        CosDictionary function;
        if (functions.Length == 1)
        {
            function = functions[0];
        }
        else
        {
            function = Stitching(0, 1, functions, steps.SkipLast(1).Select(static step => step.End), static _ => false);
        }

        var reference = writer.WriteObject(function);
        _ramps.Add((stops, alpha), reference);
        return reference;
    }

    // The ramp once per period, every other one backwards when reflecting.
    private CosIndirectReference Spread(CosIndirectReference ramp, int first, int last, bool reflect)
    {
        if (_spreads.TryGetValue((ramp, first, last, reflect), out var known))
        {
            return known;
        }

        var count = last - first;
        var function = Stitching(
            first,
            last,
            Enumerable.Repeat(ramp, count),
            Enumerable.Range(first + 1, count - 1).Select(static bound => (double)bound),
            index => reflect && ((first + index) & 1) != 0);
        var reference = writer.WriteObject(function);
        _spreads.Add((ramp, first, last, reflect), reference);
        return reference;
    }

    private static CosDictionary Stitching(
        double start,
        double end,
        IEnumerable<CosObject> functions,
        IEnumerable<double> bounds,
        Func<int, bool> backwards)
    {
        var parts = new CosArray();
        var encode = new CosArray();
        foreach (var function in functions)
        {
            var reversed = backwards(parts.Count);
            encode.Add(new CosInteger(reversed ? 1 : 0));
            encode.Add(new CosInteger(reversed ? 0 : 1));
            parts.Add(function);
        }

        var limits = new CosArray();
        foreach (var bound in bounds)
        {
            limits.Add(new CosReal(bound));
        }

        return new CosDictionary
        {
            ["FunctionType"] = new CosInteger(3),
            ["Domain"] = Reals(start, end),
            ["Functions"] = parts,
            ["Bounds"] = limits,
            ["Encode"] = encode,
        };
    }

    private static CosDictionary Exponential(SvgGradientStop from, SvgGradientStop to, bool alpha) => new()
    {
        ["FunctionType"] = new CosInteger(2),
        ["Domain"] = Reals(0, 1),
        ["C0"] = Components(from, alpha),
        ["C1"] = Components(to, alpha),
        ["N"] = new CosInteger(1),
    };

    private static CosArray Components(SvgGradientStop stop, bool alpha) => alpha
        ? Reals(stop.Opacity)
        : Reals(stop.Color.R / 255.0, stop.Color.G / 255.0, stop.Color.B / 255.0);

    private static CosArray Reals(params ReadOnlySpan<double> values)
    {
        var array = new CosArray();
        foreach (var value in values)
        {
            array.Add(new CosReal(value));
        }

        return array;
    }
}
