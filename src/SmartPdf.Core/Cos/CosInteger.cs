namespace SmartPdf.Core.Cos;

/// <summary>
/// A PDF integer object.
/// </summary>
/// <param name="value">The integer value.</param>
public sealed class CosInteger(long value) : CosObject
{
    /// <summary>Gets the integer value.</summary>
    public long Value { get; } = value;
}
