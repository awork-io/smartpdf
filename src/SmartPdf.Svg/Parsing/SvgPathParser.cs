namespace SmartPdf.Svg.Parsing;

/// <summary>Reads the <c>d</c> attribute of a path.</summary>
internal static class SvgPathParser
{
    /// <summary>Appends the path data to <paramref name="path"/>.</summary>
    /// <returns>
    /// <see langword="false"/> when the data is invalid or too long. As SVG requires, everything before the first
    /// error is kept.
    /// </returns>
    internal static bool Parse(string data, SvgPathBuilder path, int maximumSegments)
    {
        var scanner = new SvgNumberScanner(data);
        var command = '\0';
        var previous = '\0';
        var control = default(SvgPoint);

        while (!scanner.AtEnd)
        {
            if (char.IsAsciiLetter(scanner.Peek()))
            {
                command = scanner.Take();
            }
            else if (command is '\0' or 'Z' or 'z')
            {
                return false;
            }

            var relative = char.IsAsciiLetterLower(command);
            var kind = char.ToUpperInvariant(command);
            if ((previous == '\0' && kind != 'M') || path.Segments.Count >= maximumSegments)
            {
                return false;
            }

            var current = path.Current;
            switch (kind)
            {
                case 'M':
                    if (!Point(ref scanner, relative, current, out var move))
                    {
                        return false;
                    }

                    path.MoveTo(move);

                    // Further pairs after a move are lines.
                    command = relative ? 'l' : 'L';
                    break;
                case 'L':
                    if (!Point(ref scanner, relative, current, out var line))
                    {
                        return false;
                    }

                    path.LineTo(line);
                    break;
                case 'H':
                    if (!scanner.TryReadNumber(out var x))
                    {
                        return false;
                    }

                    path.LineTo(new SvgPoint(relative ? current.X + x : x, current.Y));
                    break;
                case 'V':
                    if (!scanner.TryReadNumber(out var y))
                    {
                        return false;
                    }

                    path.LineTo(new SvgPoint(current.X, relative ? current.Y + y : y));
                    break;
                case 'C':
                    if (!Point(ref scanner, relative, current, out var first)
                        || !Point(ref scanner, relative, current, out var second)
                        || !Point(ref scanner, relative, current, out var cubicEnd))
                    {
                        return false;
                    }

                    path.CubicTo(first, second, cubicEnd);
                    control = second;
                    break;
                case 'S':
                    if (!Point(ref scanner, relative, current, out var next)
                        || !Point(ref scanner, relative, current, out var smoothEnd))
                    {
                        return false;
                    }

                    path.CubicTo(previous is 'C' or 'S' ? Reflect(control, current) : current, next, smoothEnd);
                    control = next;
                    break;
                case 'Q':
                    if (!Point(ref scanner, relative, current, out var quadratic)
                        || !Point(ref scanner, relative, current, out var quadraticEnd))
                    {
                        return false;
                    }

                    path.QuadraticTo(quadratic, quadraticEnd);
                    control = quadratic;
                    break;
                case 'T':
                    if (!Point(ref scanner, relative, current, out var target))
                    {
                        return false;
                    }

                    control = previous is 'Q' or 'T' ? Reflect(control, current) : current;
                    path.QuadraticTo(control, target);
                    break;
                case 'A':
                    if (!scanner.TryReadNumber(out var rx)
                        || !scanner.TryReadNumber(out var ry)
                        || !scanner.TryReadNumber(out var rotation)
                        || !scanner.TryReadFlag(out var largeArc)
                        || !scanner.TryReadFlag(out var sweep)
                        || !Point(ref scanner, relative, current, out var arcEnd))
                    {
                        return false;
                    }

                    path.ArcTo(rx, ry, rotation, largeArc, sweep, arcEnd);
                    break;
                case 'Z':
                    path.Close();
                    break;
                default:
                    return false;
            }

            previous = kind;
        }

        return true;
    }

    private static SvgPoint Reflect(SvgPoint control, SvgPoint around) =>
        new((2 * around.X) - control.X, (2 * around.Y) - control.Y);

    private static bool Point(ref SvgNumberScanner scanner, bool relative, SvgPoint current, out SvgPoint point)
    {
        point = default;
        if (!scanner.TryReadNumber(out var x) || !scanner.TryReadNumber(out var y))
        {
            return false;
        }

        point = relative ? new SvgPoint(current.X + x, current.Y + y) : new SvgPoint(x, y);
        return true;
    }
}
