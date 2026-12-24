using System.Security.Cryptography.X509Certificates;

namespace SmartPdf.Signatures;

/// <summary>What <see cref="PdfSigner"/> writes next to the signature.</summary>
public sealed record SignatureOptions
{
    /// <summary>
    /// Gets the claimed time of signing, written to <c>/M</c> in UTC. The library never reads the clock.
    /// </summary>
    public required DateTimeOffset SigningTime { get; init; }

    /// <summary>
    /// Gets the signature field name, which cannot contain a period.
    /// When null, the first free of <c>Signature1</c>, <c>Signature2</c> and so on is used.
    /// </summary>
    public string? FieldName { get; init; }

    /// <summary>Gets why the document was signed.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets where the document was signed.</summary>
    public string? Location { get; init; }

    /// <summary>Gets how to reach the signer.</summary>
    public string? ContactInfo { get; init; }

    /// <summary>
    /// Gets the number of bytes reserved for the CMS signature. Raise it for long certificate chains.
    /// </summary>
    public int ReservedSignatureBytes { get; init; } = 8192;

    /// <summary>
    /// Gets certificates that help a verifier build the path, usually the intermediates.
    /// The signing certificate is always included.
    /// </summary>
    public IReadOnlyList<X509Certificate2> CertificateChain { get; init; } = [];
}
