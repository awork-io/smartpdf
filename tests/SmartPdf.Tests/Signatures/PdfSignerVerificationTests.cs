using System.Security.Cryptography;
using SmartPdf.Signatures;
using SmartPdf.Tests.Cos;
using Xunit;

namespace SmartPdf.Tests.Signatures;

public sealed class PdfSignerVerificationTests
{
    private static readonly SignatureOptions Options = new()
    {
        SigningTime = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero),
    };

    [Theory]
    [Spec("SIG-001/R3")]
    [InlineData("RSA")]
    [InlineData("ECDSA")]
    public void ChangingAnySingleSignedByte_FailsVerification(string algorithm)
    {
        var signed = PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Get(algorithm), Options);
        var signature = SignedPdf.Read(signed);
        var file = signed.Bytes.ToArray();
        signature.Decode().CheckSignature(verifySignatureOnly: true);

        var accepted = new List<int>();
        for (var i = 0; i < file.Length; i++)
        {
            if (i >= signature.ContentsStart && i < signature.ContentsEnd)
            {
                continue;
            }

            file[i] ^= 1;
            var cms = signature.Decode(signature.SignedContent(file));
            file[i] ^= 1;
            try
            {
                cms.CheckSignature(verifySignatureOnly: true);
                accepted.Add(i);
            }
            catch (CryptographicException)
            {
                // Expected: the digest no longer matches.
            }
        }

        Assert.Empty(accepted);
    }
}
