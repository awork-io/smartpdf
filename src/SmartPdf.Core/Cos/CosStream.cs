using System.Diagnostics.CodeAnalysis;

namespace SmartPdf.Core.Cos;

/// <summary>
/// A PDF stream object. Streams can only be written as indirect objects.
/// </summary>
/// <param name="data">The stream data. It is not copied; do not mutate it afterwards.</param>
/// <param name="compression">Compression to apply while writing.</param>
[SuppressMessage("Naming", "CA1711", Justification = "Named after the ISO 32000 object type.")]
public sealed class CosStream(ReadOnlyMemory<byte> data, CosStreamCompression compression = CosStreamCompression.None) : CosObject
{
    /// <summary>Gets the stream dictionary. The writer sets <c>/Length</c> and, for compression, <c>/Filter</c>.</summary>
    public CosDictionary Dictionary { get; } = [];

    /// <summary>Gets the data before the writer applies <see cref="Compression"/>.</summary>
    public ReadOnlyMemory<byte> Data { get; } = data;

    /// <summary>Gets the compression to apply while writing.</summary>
    public CosStreamCompression Compression { get; } = compression;
}
