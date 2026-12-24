using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Signatures;
using SmartPdf.Tests;
using SmartPdf.Tests.Conformance;
using SmartPdf.Tests.Cos;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>Signatures against qpdf, Poppler's pdfsig and veraPDF.</summary>
public sealed class SignatureConformanceTests
{
    private static readonly SignatureOptions Options = new()
    {
        SigningTime = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero),
        Reason = "Approval",
        Location = "Zürich",
    };

    [ValidatorFact("pdfsig")]
    [Spec("SIG-001/R4")]
    public void SignedDocuments_PassQpdfAndPdfsig()
    {
        using var rsa = Rsa();
        using var ecdsa = Ecdsa();
        foreach (var certificate in new[] { rsa, ecdsa })
        {
            foreach (var version in new[] { PdfVersion.Pdf17, PdfVersion.Pdf20 })
            {
                var signed = PdfSigner.Sign(SamplePdf.Create(version), certificate, Options);

                PdfValidators.AssertQpdfClean(signed);
                var report = PdfSig(signed.Bytes.ToArray());
                Assert.Equal(1, Count(report, "Signature is Valid."));
                Assert.Contains("Signature Type: ETSI.CAdES.detached", report, StringComparison.Ordinal);
                Assert.Contains("Signing Hash Algorithm: SHA-256", report, StringComparison.Ordinal);
                Assert.Contains("Total document signed", report, StringComparison.Ordinal);
            }
        }
    }

    [ValidatorFact("pdfsig")]
    [Spec("SIG-001/R4")]
    public void TwiceSignedFormDocument_KeepsBothSignaturesValid()
    {
        using var rsa = Rsa();
        using var ecdsa = Ecdsa();
        var original = SamplePdf.Create(extendCatalog: static (writer, catalog) =>
        {
            var field = writer.WriteObject(new CosDictionary { ["FT"] = new CosName("Tx"), ["T"] = CosString.FromText("name") });
            catalog["AcroForm"] = writer.WriteObject(new CosDictionary { ["Fields"] = new CosArray { field } });
        });

        var signed = PdfSigner.Sign(PdfSigner.Sign(original, rsa, Options), ecdsa, Options);

        PdfValidators.AssertQpdfClean(signed);
        var report = PdfSig(signed.Bytes.ToArray());
        Assert.Equal(2, Count(report, "Signature is Valid."));
        Assert.Contains("Signature Field Name: Signature1", report, StringComparison.Ordinal);
        Assert.Contains("Signature Field Name: Signature2", report, StringComparison.Ordinal);
        Assert.Equal(1, Count(report, "Total document signed"));
    }

    [ValidatorFact("pdfsig")]
    [Spec("SIG-001/R4")]
    public void TamperedDocument_FailsPdfsig()
    {
        using var rsa = Rsa();
        var bytes = PdfSigner.Sign(SamplePdf.Create(), rsa, Options).Bytes.ToArray();

        // The reason text is inside the signed range and can change without moving anything.
        bytes[bytes.AsSpan().IndexOf("Approval"u8)] = (byte)'a';

        var report = PdfSig(bytes);
        Assert.Contains("Digest Mismatch", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Signature is Valid.", report, StringComparison.Ordinal);
    }

    [ValidatorFact("verapdf")]
    [Spec("SIG-001/R2")]
    public void SignedPdfA2bDocument_StaysPdfA2b()
    {
        using var rsa = Rsa();

        var signed = PdfSigner.Sign(
            SampleReport.Create().Write(new DocumentSettings(PdfA2b: true, PdfUA1: false)), rsa, Options);

        Assert.Empty(VeraPdf.Failures(signed, "2b"));
        PdfValidators.AssertQpdfClean(signed);
    }

    private static string PdfSig(byte[] pdf)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".pdf");
        File.WriteAllBytes(path, pdf);
        try
        {
            // -nocert: the test certificates are self-signed, so only the digest and signature are judged.
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdfsig"), "-nocert", path);
            Assert.True(exitCode == 0, output + error);
            return output;
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static int Count(string text, string part) => text.Split(part).Length - 1;

    private static X509Certificate2 Rsa()
    {
        using var key = RSA.Create(2048);
        return SelfSign(new CertificateRequest("CN=SmartPdf RSA", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    private static X509Certificate2 Ecdsa()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return SelfSign(new CertificateRequest("CN=SmartPdf ECDSA", key, HashAlgorithmName.SHA256));
    }

    private static X509Certificate2 SelfSign(CertificateRequest request) => request.CreateSelfSigned(
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2046, 1, 1, 0, 0, 0, TimeSpan.Zero));
}
