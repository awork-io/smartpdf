namespace SmartPdf.Svg.Parsing;

/// <summary>Reads the <c>transform</c> attribute.</summary>
internal static class SvgTransformParser
{
    private const int MaximumFunctions = 64;

    internal static bool TryParse(string text, out SvgMatrix matrix)
    {
        matrix = SvgMatrix.Identity;
        var scanner = new SvgNumberScanner(text);
        Span<double> values = stackalloc double[6];
        for (var functions = 0; !scanner.AtEnd; functions++)
        {
            var open = scanner.Rest.IndexOf('(');
            if (open <= 0 || functions >= MaximumFunctions)
            {
                return false;
            }

            var name = scanner.Rest[..open].Trim().ToString();
            for (var i = 0; i <= open; i++)
            {
                scanner.Take();
            }

            var count = 0;
            while (count < values.Length && scanner.TryReadNumber(out values[count]))
            {
                count++;
            }

            if (scanner.Take() != ')' || !TryCreate(name, values[..count], out var next))
            {
                return false;
            }

            matrix = matrix.Multiply(next);
        }

        return true;
    }

    private static bool TryCreate(string name, ReadOnlySpan<double> values, out SvgMatrix matrix)
    {
        SvgMatrix? result = (name, values.Length) switch
        {
            ("matrix", 6) => new SvgMatrix(values[0], values[1], values[2], values[3], values[4], values[5]),
            ("translate", 1) => Translate(values[0], 0),
            ("translate", 2) => Translate(values[0], values[1]),
            ("scale", 1) => new SvgMatrix(values[0], 0, 0, values[0], 0, 0),
            ("scale", 2) => new SvgMatrix(values[0], 0, 0, values[1], 0, 0),
            ("rotate", 1) => Rotate(values[0]),
            ("rotate", 3) => Translate(values[1], values[2]).Multiply(Rotate(values[0])).Multiply(Translate(-values[1], -values[2])),
            ("skewX", 1) => new SvgMatrix(1, 0, Math.Tan(double.DegreesToRadians(values[0])), 1, 0, 0),
            ("skewY", 1) => new SvgMatrix(1, Math.Tan(double.DegreesToRadians(values[0])), 0, 1, 0, 0),
            _ => null,
        };
        matrix = result ?? SvgMatrix.Identity;
        return result is not null;
    }

    private static SvgMatrix Translate(double x, double y) => new(1, 0, 0, 1, x, y);

    private static SvgMatrix Rotate(double degrees)
    {
        var (sin, cos) = Math.SinCos(double.DegreesToRadians(degrees % 360));
        return new SvgMatrix(cos, sin, -sin, cos, 0, 0);
    }
}
