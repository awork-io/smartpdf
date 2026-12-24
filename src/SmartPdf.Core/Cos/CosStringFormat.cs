namespace SmartPdf.Core.Cos;

/// <summary>
/// The syntax used to write a string. Both forms carry the same bytes.
/// </summary>
public enum CosStringFormat
{
    /// <summary>Literal for ASCII content, hexadecimal for anything else.</summary>
    Auto,

    /// <summary>Literal syntax <c>(...)</c> with escapes.</summary>
    Literal,

    /// <summary>Hexadecimal syntax <c>&lt;...&gt;</c>.</summary>
    Hex,
}
