namespace SmartPdf.Core.Model;

/// <summary>
/// Resource bytes held in the document. In JSON they are Base64 text.
/// </summary>
public sealed record InlineResource : ResourceSource
{
    /// <summary>
    /// Creates an inline resource.
    /// </summary>
    /// <param name="data">The bytes. They are copied.</param>
    public InlineResource(ReadOnlyMemory<byte> data) => Data = data.ToArray();

    /// <summary>The resource bytes.</summary>
    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>
    /// Compares the bytes.
    /// </summary>
    /// <param name="other">The resource to compare with.</param>
    public bool Equals(InlineResource? other) => other is not null && Data.Span.SequenceEqual(other.Data.Span);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.AddBytes(Data.Span);
        return hash.ToHashCode();
    }
}
