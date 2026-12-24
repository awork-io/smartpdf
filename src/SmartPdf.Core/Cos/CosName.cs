using System.Text;

namespace SmartPdf.Core.Cos;

/// <summary>
/// A PDF name object: a sequence of bytes without NUL, stored without the leading slash and unescaped.
/// </summary>
public sealed class CosName : CosObject, IEquatable<CosName>
{
    private readonly byte[] _bytes;

    /// <summary>Creates a name from text, encoded as UTF-8.</summary>
    /// <param name="value">The name without the leading slash.</param>
    /// <exception cref="ArgumentException">The name contains a NUL character.</exception>
    public CosName(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _bytes = Validate(Encoding.UTF8.GetBytes(value));
    }

    /// <summary>Creates a name from raw bytes.</summary>
    /// <param name="bytes">The name bytes without the leading slash. They are copied.</param>
    /// <exception cref="ArgumentException">The name contains a NUL byte.</exception>
    public CosName(ReadOnlySpan<byte> bytes) => _bytes = Validate(bytes.ToArray());

    /// <summary>Gets the unescaped name bytes.</summary>
    public ReadOnlySpan<byte> Bytes => _bytes;

    /// <summary>Converts text to a name.</summary>
    /// <param name="value">The name without the leading slash.</param>
    public static implicit operator CosName(string value) => new(value);

    /// <inheritdoc/>
    public bool Equals(CosName? other) => other is not null && Bytes.SequenceEqual(other.Bytes);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CosName);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.AddBytes(_bytes);
        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString() => Encoding.UTF8.GetString(_bytes);

    private static byte[] Validate(byte[] bytes) =>
        bytes.AsSpan().Contains((byte)0)
            ? throw new ArgumentException("A PDF name cannot contain NUL.", nameof(bytes))
            : bytes;
}
