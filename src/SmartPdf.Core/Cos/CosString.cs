namespace SmartPdf.Core.Cos;

/// <summary>
/// A PDF string object holding raw bytes. Text encoding is the caller's concern.
/// </summary>
/// <param name="bytes">The string bytes. They are not copied; do not mutate them afterwards.</param>
/// <param name="format">The syntax to write.</param>
public sealed class CosString(ReadOnlyMemory<byte> bytes, CosStringFormat format = CosStringFormat.Auto) : CosObject
{
    /// <summary>Gets the string bytes.</summary>
    public ReadOnlyMemory<byte> Bytes { get; } = bytes;

    /// <summary>Gets the syntax to write.</summary>
    public CosStringFormat Format { get; } = format;
}
