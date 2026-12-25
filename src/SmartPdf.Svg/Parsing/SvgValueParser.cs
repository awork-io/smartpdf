using System.Globalization;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Parsing;

/// <summary>Reads lengths, opacities and colors.</summary>
internal static class SvgValueParser
{
    /// <summary>Reads a length in CSS pixels.</summary>
    /// <param name="text">The attribute value.</param>
    /// <param name="percentOf">What 100 % stands for.</param>
    /// <param name="value">The length in pixels.</param>
    /// <param name="em">What 1 em stands for; shapes use the CSS initial font size.</param>
    internal static bool TryLength(string text, double percentOf, out double value, double em = 16)
    {
        var scanner = new SvgNumberScanner(text);
        if (!scanner.TryReadNumber(out value))
        {
            return false;
        }

        double? factor = scanner.Rest.Trim().ToString().ToLowerInvariant() switch
        {
            "" or "px" => 1,
            "pt" => 96.0 / 72,
            "pc" => 16,
            "in" => 96,
            "cm" => 96 / 2.54,
            "mm" => 96 / 25.4,
            "q" => 96 / 101.6,
            "em" => em,
            "ex" => em / 2,
            "%" => percentOf / 100,
            _ => null,
        };
        value *= factor ?? 0;
        return factor is not null && Math.Abs(value) <= SvgNumberScanner.Limit;
    }

    /// <summary>Reads a number or percentage, limited to the range 0 to 1.</summary>
    internal static bool TryOpacity(string text, out double opacity)
    {
        var scanner = new SvgNumberScanner(text);
        if (!scanner.TryReadNumber(out opacity))
        {
            return false;
        }

        var rest = scanner.Rest.Trim();
        if (rest is "%")
        {
            opacity /= 100;
        }
        else if (!rest.IsEmpty)
        {
            return false;
        }

        opacity = Math.Clamp(opacity, 0, 1);
        return true;
    }

    /// <summary>Reads a hex, <c>rgb()</c> or named color. The alpha channel holds any transparency.</summary>
    internal static bool TryColor(string text, out Color color)
    {
        color = default;
        var value = text.Trim().ToLowerInvariant();
        if (value.StartsWith('#'))
        {
            return TryHex(value.AsSpan(1), out color);
        }

        if (value.StartsWith("rgb(", StringComparison.Ordinal) || value.StartsWith("rgba(", StringComparison.Ordinal))
        {
            return TryRgb(value, out color);
        }

        if (value == "transparent")
        {
            color = Color.Rgba(0, 0, 0, 0);
            return true;
        }

        if (!SvgNamedColors.Values.TryGetValue(value, out var rgb))
        {
            return false;
        }

        color = Color.Rgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    private static bool TryHex(ReadOnlySpan<char> digits, out Color color)
    {
        color = default;
        if (digits.Length is not (3 or 4 or 6 or 8)
            || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        // "#abc" is short for "#aabbcc".
        var shortForm = digits.Length <= 4;
        var width = shortForm ? 4 : 8;
        var channels = digits.Length == (shortForm ? 3 : 6) ? 3 : 4;
        Span<byte> values = [0, 0, 0, byte.MaxValue];
        for (var i = 0; i < channels; i++)
        {
            var channel = (number >> (width * (channels - 1 - i))) & (shortForm ? 0xFu : 0xFFu);
            values[i] = (byte)(shortForm ? channel * 17 : channel);
        }

        color = Color.Rgba(values[0], values[1], values[2], values[3]);
        return true;
    }

    private static bool TryRgb(string value, out Color color)
    {
        color = default;
        var open = value.IndexOf('(');
        if (!value.EndsWith(')'))
        {
            return false;
        }

        var parts = value[(open + 1)..^1].Split([',', '/', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is not (3 or 4))
        {
            return false;
        }

        Span<byte> values = [0, 0, 0, byte.MaxValue];
        for (var i = 0; i < parts.Length; i++)
        {
            var scanner = new SvgNumberScanner(parts[i]);
            if (!scanner.TryReadNumber(out var number) || scanner.Rest is not ("" or "%"))
            {
                return false;
            }

            // Colors run to 255 and alpha to 1; both can be percentages.
            var full = scanner.Rest is "%" ? 100 : i == 3 ? 1 : 255;
            values[i] = (byte)Math.Round(Math.Clamp(number / full, 0, 1) * 255);
        }

        color = Color.Rgba(values[0], values[1], values[2], values[3]);
        return true;
    }
}
