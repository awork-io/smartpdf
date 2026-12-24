namespace SmartPdf.Core.Cos;

/// <summary>
/// Compression the writer applies to stream data.
/// </summary>
public enum CosStreamCompression
{
    /// <summary>Write the data as is. It may already be encoded, as declared by <c>/Filter</c>.</summary>
    None,

    /// <summary>Compress with zlib and declare <c>/FlateDecode</c>.</summary>
    Flate,
}
