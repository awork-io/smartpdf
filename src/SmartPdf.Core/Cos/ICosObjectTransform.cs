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
    /// <param name="dictionary">The stream dictionary as written, without <c>/Length</c>. Do not change it.</param>
    /// <param name="encodedData">The encoded stream data.</param>
    ReadOnlyMemory<byte> TransformStreamData(
        CosIndirectReference owner,
        CosDictionary dictionary,
        ReadOnlyMemory<byte> encodedData);

    /// <summary>
    /// Gets the encryption dictionary, or <c>null</c> when the transform does not encrypt. The writer writes
    /// it untransformed and adds <c>/Encrypt</c> to the trailer. It requires PDF 2.0.
    /// </summary>
    CosDictionary? EncryptDictionary => null;
}
