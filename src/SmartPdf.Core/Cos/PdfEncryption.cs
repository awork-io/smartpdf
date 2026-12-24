namespace SmartPdf.Core.Cos;

/// <summary>
/// Settings for AES-256 password encryption of a PDF 2.0 file (ISO 32000-2 §7.6, revision 6).
/// </summary>
public sealed class PdfEncryption
{
    /// <summary>
    /// Gets the secret from which the file key, salts and initialization vectors are derived: at least 32
    /// bytes. The library never reads a random generator, so the caller supplies the randomness, for example
    /// <c>RandomNumberGenerator.GetBytes(32)</c>. Use a new value for every document and keep it secret.
    /// The same seed, settings and content give byte-identical output.
    /// </summary>
    public required ReadOnlyMemory<byte> Seed { get; init; }

    /// <summary>
    /// Gets the password that opens the document. Empty lets anyone open it, restricted to
    /// <see cref="Permissions"/>. Only the first 127 UTF-8 bytes count. The text is used as given, so pass
    /// non-ASCII passwords in Unicode NFKC form.
    /// </summary>
    public string UserPassword { get; init; } = string.Empty;

    /// <summary>
    /// Gets the password that opens the document without restrictions. When <c>null</c> or empty, it is
    /// derived from <see cref="Seed"/> and nobody knows it.
    /// </summary>
    public string? OwnerPassword { get; init; }

    /// <summary>Gets what the user password allows.</summary>
    public PdfPermissions Permissions { get; init; } = PdfPermissions.All;

    /// <summary>
    /// Gets a value indicating whether <c>/Metadata</c> streams are encrypted. Set to <c>false</c> so that
    /// search tools can read the XMP metadata without a password.
    /// </summary>
    public bool EncryptMetadata { get; init; } = true;
}
