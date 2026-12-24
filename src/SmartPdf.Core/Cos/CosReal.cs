namespace SmartPdf.Core.Cos;

/// <summary>
/// A PDF real number object.
/// </summary>
public sealed class CosReal : CosObject
{
    /// <summary>Creates a real number.</summary>
    /// <param name="value">A finite value.</param>
    /// <exception cref="ArgumentOutOfRangeException">The value is NaN or infinite.</exception>
    public CosReal(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "PDF cannot express NaN or infinity.");
        }

        Value = value;
    }

    /// <summary>Gets the numeric value.</summary>
    public double Value { get; }
}
