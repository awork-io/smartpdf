namespace SmartPdf.Core.Cos;

/// <summary>
/// Reserves a fixed number of bytes in the output to be filled in later with
/// <see cref="CosWriter.Patch"/>, for example a signature's <c>/ByteRange</c> and <c>/Contents</c>.
/// Each instance can be written once. Placeholder bytes are never transformed.
/// </summary>
public sealed class CosPlaceholder : CosObject
{
    /// <summary>Reserves bytes that read as <c>null</c> until patched.</summary>
    /// <param name="width">Number of bytes to reserve, at least 4.</param>
    public CosPlaceholder(int width)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 4);
        Width = width;
    }

    private CosPlaceholder(int width, bool isHexString)
    {
        Width = width;
        IsHexString = isHexString;
    }

    /// <summary>Gets the number of reserved bytes.</summary>
    public int Width { get; }

    /// <summary>Gets a value indicating whether this reserves a hexadecimal string.</summary>
    public bool IsHexString { get; }

    /// <summary>
    /// Reserves a hexadecimal string. It can only be patched with a <see cref="CosString"/>;
    /// unused capacity stays as zero digits inside the string.
    /// </summary>
    /// <param name="byteCapacity">Largest number of string bytes that will be patched in.</param>
    public static CosPlaceholder HexString(int byteCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(byteCapacity, 1);
        return new CosPlaceholder(checked((byteCapacity * 2) + 2), isHexString: true);
    }
}
