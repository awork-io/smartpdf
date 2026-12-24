using System.Text;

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

    /// <summary>
    /// Creates a PDF text string (ISO 32000 §7.9.2): printable ASCII as is, anything else as UTF-16BE
    /// with a byte order mark. Unpaired surrogates become U+FFFD.
    /// </summary>
    /// <param name="text">The text.</param>
    public static CosString FromText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.AsSpan().ContainsAnyExceptInRange(' ', '~')
            ? new CosString((byte[])[0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(text)], CosStringFormat.Hex)
            : new CosString(Encoding.ASCII.GetBytes(text));
    }
}
