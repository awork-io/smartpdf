namespace SmartPdf.Core.Cos;

/// <summary>
/// A PDF boolean object.
/// </summary>
public sealed class CosBoolean : CosObject
{
    private CosBoolean(bool value) => Value = value;

    /// <summary>Gets the <c>true</c> instance.</summary>
    public static CosBoolean True { get; } = new(true);

    /// <summary>Gets the <c>false</c> instance.</summary>
    public static CosBoolean False { get; } = new(false);

    /// <summary>Gets the boolean value.</summary>
    public bool Value { get; }

    /// <summary>Returns the instance for <paramref name="value"/>.</summary>
    /// <param name="value">The boolean value.</param>
    public static CosBoolean From(bool value) => value ? True : False;
}
