namespace SmartPdf.Core.Model;

/// <summary>
/// Represents a physical length stored in PDF points (1 pt = 1/72 inch).
/// </summary>
/// <param name="Points">The length value in PDF points.</param>
public readonly record struct Length(double Points)
{
    private const double PointsPerInch = 72.0;
    private const double MillimetersPerInch = 25.4;

    /// <summary>
    /// Gets a zero length.
    /// </summary>
    public static Length Zero => new(0);

    /// <summary>
    /// Creates a length from PDF points.
    /// </summary>
    public static Length Pt(double points) => new(points);

    /// <summary>
    /// Creates a length from millimeters.
    /// </summary>
    public static Length Mm(double millimeters) => new(millimeters * PointsPerInch / MillimetersPerInch);

    /// <summary>
    /// Creates a length from centimeters.
    /// </summary>
    public static Length Cm(double centimeters) => Mm(centimeters * 10.0);

    /// <summary>
    /// Creates a length from inches.
    /// </summary>
    public static Length In(double inches) => new(inches * PointsPerInch);
}
