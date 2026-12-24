namespace SmartPdf.Core.Cos;

/// <summary>
/// Transforms the bytes of each indirect object while it is written. This is the seam for encryption.
/// The trailer and <see cref="CosPlaceholder"/> values are never transformed.
/// </summary>
public interface ICosObjectTransform
{
    /// <summary>Transforms the raw bytes of a string, before escaping.</summary>
    /// <param name="owner">The indirect object that contains the string.</param>
    /// <param name="value">The string bytes.</param>
    ReadOnlyMemory<byte> TransformString(CosIndirectReference owner, ReadOnlyMemory<byte> value);

    /// <summary>Transforms stream data after compression. <c>/Length</c> reflects the result.</summary>
    /// <param name="owner">The stream object.</param>
    /// <param name="encodedData">The encoded stream data.</param>
    ReadOnlyMemory<byte> TransformStreamData(CosIndirectReference owner, ReadOnlyMemory<byte> encodedData);
}
