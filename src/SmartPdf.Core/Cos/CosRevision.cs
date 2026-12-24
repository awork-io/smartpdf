using System.Buffers;

namespace SmartPdf.Core.Cos;

/// <summary>
/// A finished PDF file: the initial document or an incremental update of it.
/// </summary>
public sealed class CosRevision
{
    internal CosRevision(
        ReadOnlyMemory<byte> bytes,
        int xrefOffset,
        int size,
        CosDictionary trailer,
        IReadOnlyList<int> freeObjectNumbers,
        ICosObjectTransform? transform = null)
    {
        Bytes = bytes;
        XRefOffset = xrefOffset;
        Size = size;
        Trailer = trailer;
        FreeObjectNumbers = freeObjectNumbers;
        Transform = transform;
    }

    /// <summary>
    /// Gets the complete file. The memory reflects later <see cref="CosWriter.Patch"/> calls.
    /// </summary>
    public ReadOnlyMemory<byte> Bytes { get; }

    internal int XRefOffset { get; }

    internal int Size { get; }

    // Trailer entries that carry over to the next update (without /Size and /Prev).
    internal CosDictionary Trailer { get; }

    internal IReadOnlyList<int> FreeObjectNumbers { get; }

    internal ICosObjectTransform? Transform { get; }

    /// <summary>Writes the file to a stream.</summary>
    /// <param name="destination">The target stream.</param>
    public void WriteTo(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Write(Bytes.Span);
    }

    /// <summary>Writes the file to a buffer writer.</summary>
    /// <param name="destination">The target buffer writer.</param>
    public void WriteTo(IBufferWriter<byte> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Write(Bytes.Span);
    }
}
