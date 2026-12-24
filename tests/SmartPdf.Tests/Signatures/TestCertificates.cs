using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace SmartPdf.Tests.Signatures;

/// <summary>Throwaway self-signed signing certificates.</summary>
internal static class TestCertificates
{
    internal static X509Certificate2 Rsa { get; } = CreateRsa("CN=SmartPdf RSA Signer, O=SmartPdf, C=DE");

    internal static X509Certificate2 Ecdsa { get; } = CreateEcdsa("CN=SmartPdf ECDSA Signer");

    internal static X509Certificate2 Get(string algorithm) => algorithm == "RSA" ? Rsa : Ecdsa;

    internal static X509Certificate2 CreateRsa(string subject)
    {
        using var key = RSA.Create(2048);
        return SelfSign(new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    private static X509Certificate2 CreateEcdsa(string subject)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return SelfSign(new CertificateRequest(subject, key, HashAlgorithmName.SHA256));
    }

    private static X509Certificate2 SelfSign(CertificateRequest request) => request.CreateSelfSigned(
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2046, 1, 1, 0, 0, 0, TimeSpan.Zero));
}
