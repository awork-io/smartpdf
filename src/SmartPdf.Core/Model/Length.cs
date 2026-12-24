using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SmartPdf.Core.Model;

/// <summary>
/// Represents a physical length stored in PDF points (1 pt = 1/72 inch).
/// </summary>
/// <param name="Points">The length value in PDF points.</param>
public readonly partial record struct Length(double Points)
{
    /// <summary>The unit string format, without anchors, shared with the JSON Schema.</summary>
    internal const string Pattern = @"(-?[0-9]+(?:\.[0-9]+)?)(pt|mm|cm|in)";

    private const double PointsPerInch = 72.0;
    private const double MillimetersPerInch = 25.4;

    /// <summary>
    /// Gets a zero length.
    /// </summary>
    public static Length Zero => new(0);

    /// <summary>
    /// Creates a length from PDF points.
    /// </summary>
    /// <param name="points">The value in points.</param>
    public static Length Pt(double points) => new(points);

    /// <summary>
    /// Converts a number of points to a length, so that <c>FontSize = 9.5</c> works.
    /// </summary>
    /// <param name="points">The value in points.</param>
    public static implicit operator Length(double points) => Pt(points);

    /// <summary>
    /// Creates a length from millimeters.
    /// </summary>
    /// <param name="millimeters">The value in millimeters.</param>
    public static Length Mm(double millimeters) => new(millimeters * PointsPerInch / MillimetersPerInch);

    /// <summary>
    /// Creates a length from centimeters.
    /// </summary>
    /// <param name="centimeters">The value in centimeters.</param>
    public static Length Cm(double centimeters) => Mm(centimeters * 10.0);

    /// <summary>
    /// Creates a length from inches.
    /// </summary>
    /// <param name="inches">The value in inches.</param>
    public static Length In(double inches) => new(inches * PointsPerInch);

    /// <summary>
    /// Parses a length with a unit, for example <c>"20mm"</c>, <c>"2cm"</c>, <c>"1in"</c> or <c>"12pt"</c>.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <returns>The parsed length.</returns>
    /// <exception cref="FormatException">The text is not a number followed by a supported unit.</exception>
    public static Length Parse(string text) =>
        TryParse(text, out var length)
            ? length
            : throw new FormatException($"'{text}' is not a length. Use a number with pt, mm, cm or in, for example \"20mm\".");

    /// <summary>
    /// Tries to parse a length with a unit, for example <c>"20mm"</c>.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="length">The parsed length.</param>
    /// <returns><see langword="true"/> if the text is a length.</returns>
    public static bool TryParse([NotNullWhen(true)] string? text, out Length length)
    {
        length = default;
        var match = text is null ? Match.Empty : UnitString().Match(text);
        if (!match.Success)
        {
            return false;
        }

        var value = double.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture);
        length = match.Groups[2].Value switch
        {
            "mm" => Mm(value),
            "cm" => Cm(value),
            "in" => In(value),
            _ => Pt(value),
        };

        return double.IsFinite(length.Points);
    }

    [GeneratedRegex(@"\A" + Pattern + @"\z")]
    private static partial Regex UnitString();
}
