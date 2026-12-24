using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Signatures;
using SmartPdf.Tests.Conformance;
using SmartPdf.Tests.Cos;
using UglyToad.PdfPig;
using Xunit;

namespace SmartPdf.Tests.Signatures;

public sealed class PdfSignerTests
{
    private static readonly SignatureOptions Options = new()
    {
        SigningTime = new DateTimeOffset(2026, 12, 24, 12, 30, 15, TimeSpan.FromHours(1)),
    };

    [Theory]
    [Spec("SIG-001/R1")]
    [InlineData("RSA")]
    [InlineData("ECDSA")]
    public void Sign_AppendsAnIncrementalUpdateWhoseByteRangeSkipsOnlyContents(string algorithm)
    {
        var original = SamplePdf.Create();

        var signed = PdfSigner.Sign(original, TestCertificates.Get(algorithm), Options);

        Assert.True(signed.Bytes.Span.StartsWith(original.Bytes.Span));
        var text = CosText.Latin1(signed.Bytes);
        var signature = SignedPdf.Read(signed);
        Assert.EndsWith("/Contents ", text[..signature.ContentsStart], StringComparison.Ordinal);
        Assert.Matches("^<[0-9A-F]+>$", text[signature.ContentsStart..signature.ContentsEnd]);
        Assert.Equal((2 * 8192) + 2, signature.ContentsEnd - signature.ContentsStart);
        Assert.Equal(signed.Bytes.Length, signature.SignedEnd);
        Assert.Contains("/Type /Sig /Filter /Adobe.PPKLite /SubFilter /ETSI.CAdES.detached", text, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("SIG-001/R1")]
    [InlineData("RSA")]
    [InlineData("ECDSA")]
    public void Sign_WritesADetachedCmsWithThePadesAttributes(string algorithm)
    {
        var certificate = TestCertificates.Get(algorithm);

        var cms = SignedPdf.Read(PdfSigner.Sign(SamplePdf.Create(), certificate, Options)).Decode();

        cms.CheckSignature(verifySignatureOnly: true);
        Assert.True(cms.Detached);
        Assert.Equal("1.2.840.113549.1.7.1", cms.ContentInfo.ContentType.Value);
        var signer = Assert.Single(cms.SignerInfos.Cast<SignerInfo>());
        Assert.Equal("2.16.840.1.101.3.4.2.1", signer.DigestAlgorithm.Value);
        Assert.Equal(certificate.RawData, signer.Certificate!.RawData);
        Assert.Equal(certificate.RawData, Assert.Single(cms.Certificates.Cast<X509Certificate2>()).RawData);

        // content-type, message-digest and signing-certificate-v2; no signing-time.
        Assert.Equal(
            ["1.2.840.113549.1.9.16.2.47", "1.2.840.113549.1.9.3", "1.2.840.113549.1.9.4"],
            signer.SignedAttributes.Cast<CryptographicAttributeObject>().Select(static a => a.Oid.Value!).Order(StringComparer.Ordinal));
    }

    [Fact]
    [Spec("SIG-001/R1")]
    public void SigningCertificateV2_NamesTheCertificateByHashIssuerAndSerial()
    {
        var certificate = TestCertificates.Rsa;
        var cms = SignedPdf.Read(PdfSigner.Sign(SamplePdf.Create(), certificate, Options)).Decode();
        var attribute = cms.SignerInfos[0].SignedAttributes.Cast<CryptographicAttributeObject>()
            .Single(static a => a.Oid.Value == "1.2.840.113549.1.9.16.2.47");

        var essCertId = new AsnReader(attribute.Values[0].RawData, AsnEncodingRules.DER)
            .ReadSequence().ReadSequence().ReadSequence();

        // SHA-256 is the default hash algorithm, which DER leaves out.
        Assert.Equal(SHA256.HashData(certificate.RawData), essCertId.ReadOctetString());
        var issuerSerial = essCertId.ReadSequence();
        var directoryName = issuerSerial.ReadSequence().ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 4, isConstructed: true));
        Assert.Equal(certificate.IssuerName.RawData, directoryName.ReadEncodedValue().ToArray());
        Assert.Equal(new BigInteger(certificate.SerialNumberBytes.Span, isUnsigned: false, isBigEndian: true), issuerSerial.ReadInteger());
        Assert.False(essCertId.HasData);
    }

    [Theory]
    [Spec("SIG-001/R1")]
    [InlineData(false)]
    [InlineData(true)]
    public void Sign_SignsARenderedDocument(bool pdf20)
    {
        var original = SampleReport.Create().Write(new DocumentSettings(PdfA2b: false, PdfUA1: false) { PdfA4 = pdf20 });

        var signed = PdfSigner.Sign(original, TestCertificates.Rsa, Options);

        SignedPdf.Read(signed).Decode().CheckSignature(verifySignatureOnly: true);
        using var document = PdfDocument.Open(signed.Bytes.ToArray(), SamplePdf.Parsing(pdf20 ? PdfVersion.Pdf20 : PdfVersion.Pdf17));
        Assert.Equal(1, document.NumberOfPages);
    }

    [Fact]
    [Spec("SIG-001/R1")]
    public void Sign_RejectsACertificateWithoutAPrivateKey()
    {
        using var publicOnly = X509CertificateLoader.LoadCertificate(TestCertificates.Rsa.RawData);

        var error = Assert.Throws<ArgumentException>(() => PdfSigner.Sign(SamplePdf.Create(), publicOnly, Options));

        Assert.Equal("certificate", error.ParamName);
    }

    [Fact]
    [Spec("SIG-001/R1")]
    public void Sign_RejectsAnEncryptedRevision()
    {
        var encrypted = SamplePdf.Create(
            PdfVersion.Pdf20, transform: new CosEncryptionTransform(new PdfEncryption { Seed = new byte[32] }));

        var error = Assert.Throws<ArgumentException>(() => PdfSigner.Sign(encrypted, TestCertificates.Rsa, Options));

        Assert.Equal("revision", error.ParamName);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_WritesTheOptionsIntoTheSignatureDictionary()
    {
        var options = Options with { Reason = "Approval (final)", Location = "Zürich", ContactInfo = "ada@example.com" };

        var text = CosText.Latin1(PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, options).Bytes);

        Assert.Contains("/M (D:20261224113015Z)", text, StringComparison.Ordinal);
        Assert.Contains(@"/Reason (Approval \(final\))", text, StringComparison.Ordinal);
        Assert.Contains("/Location <FEFF005A00FC0072006900630068>", text, StringComparison.Ordinal);
        Assert.Contains("/ContactInfo (ada@example.com)", text, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_LeavesOutAbsentOptions()
    {
        var text = CosText.Latin1(PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options).Bytes);

        Assert.DoesNotContain("/Reason", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/Location", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/ContactInfo", text, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_AddsAnInvisibleWidgetOnTheFirstPageAndAnAcroForm()
    {
        var signed = PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options with { FieldName = "Approver" });

        // SamplePdf is catalog 1, pages 2, page 3, contents 4; the signature is 5 and the widget 6.
        var widget = Object(signed, 6);
        Assert.Contains("/Type /Annot /Subtype /Widget /FT /Sig /T (Approver) /V 5 0 R /F 132", widget, StringComparison.Ordinal);
        Assert.Contains("/Rect [0 0 0 0] /P 3 0 R", widget, StringComparison.Ordinal);
        Assert.Contains("/AcroForm << /Fields [6 0 R] /SigFlags 3 >>", Object(signed, 1), StringComparison.Ordinal);
        Assert.Contains("/Annots [6 0 R]", Object(signed, 3), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_KeepsAnExistingDirectAcroForm()
    {
        var original = SamplePdf.Create(extendCatalog: static (writer, catalog) => catalog["AcroForm"] = Form(writer));

        var signed = PdfSigner.Sign(original, TestCertificates.Rsa, Options);

        Assert.Contains(
            "/AcroForm << /Fields [5 0 R 7 0 R] /DR << /Font << >> >> /SigFlags 3 >>",
            Object(signed, 1),
            StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_UpdatesAnIndirectAcroFormInPlace()
    {
        var original = SamplePdf.Create(
            extendCatalog: static (writer, catalog) => catalog["AcroForm"] = writer.WriteObject(Form(writer)));

        var signed = PdfSigner.Sign(original, TestCertificates.Rsa, Options);

        // The field is 5 and the form 6; the signature is 7 and the widget 8.
        Assert.Contains("/Fields [5 0 R 8 0 R]", Object(signed, 6), StringComparison.Ordinal);
        Assert.Contains("/SigFlags 3", Object(signed, 6), StringComparison.Ordinal);
        Assert.Contains("/AcroForm 6 0 R", Object(signed, 1), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_FollowsIndirectArraysAndANestedPageTree()
    {
        var writer = CosWriter.CreateIncrementalUpdate(SamplePdf.Create());
        var fields = writer.WriteObject(new CosArray());
        var link = writer.WriteObject(new CosDictionary { ["Type"] = new CosName("Annot"), ["Subtype"] = new CosName("Link") });
        var annotations = writer.WriteObject(new CosArray { link });
        var node = writer.Reserve();
        writer.WriteObject(new CosIndirectReference(1), new CosDictionary
        {
            ["Type"] = new CosName("Catalog"),
            ["Pages"] = new CosIndirectReference(2),
            ["AcroForm"] = new CosDictionary { ["Fields"] = fields },
        });
        writer.WriteObject(new CosIndirectReference(2), new CosDictionary
        {
            ["Type"] = new CosName("Pages"),
            ["Kids"] = new CosArray { node },
            ["Count"] = new CosInteger(1),
        });
        writer.WriteObject(node, new CosDictionary
        {
            ["Type"] = new CosName("Pages"),
            ["Parent"] = new CosIndirectReference(2),
            ["Kids"] = new CosArray { new CosIndirectReference(3) },
            ["Count"] = new CosInteger(1),
        });
        writer.WriteObject(new CosIndirectReference(3), new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = node,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(200), new CosInteger(200) },
            ["Annots"] = annotations,
        });

        var signed = PdfSigner.Sign(writer.Finish(), TestCertificates.Rsa, Options);

        // The signature is 9 and the widget 10.
        Assert.Contains("/Annots [6 0 R 10 0 R]", Object(signed, 3), StringComparison.Ordinal);
        Assert.Contains("/AcroForm << /Fields [10 0 R] /SigFlags 3 >>", Object(signed, 1), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_NumbersFieldNamesAndKeepsEarlierSignaturesValid()
    {
        var first = PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options);

        var second = PdfSigner.Sign(first, TestCertificates.Ecdsa, Options);

        Assert.True(second.Bytes.Span.StartsWith(first.Bytes.Span));
        var text = CosText.Latin1(second.Bytes);
        Assert.Contains("/T (Signature1)", text, StringComparison.Ordinal);
        Assert.Contains("/T (Signature2)", text, StringComparison.Ordinal);
        Assert.Contains("/AcroForm << /Fields [6 0 R 8 0 R] /SigFlags 3 >>", Object(second, 1), StringComparison.Ordinal);
        Assert.Contains("/Annots [6 0 R 8 0 R]", Object(second, 3), StringComparison.Ordinal);
        Assert.Equal(first.Bytes.Length, SignedPdf.Read(second, 0).SignedEnd);
        Assert.Equal(second.Bytes.Length, SignedPdf.Read(second, 1).SignedEnd);
        SignedPdf.Read(second, 0).Decode().CheckSignature(verifySignatureOnly: true);
        SignedPdf.Read(second, 1).Decode().CheckSignature(verifySignatureOnly: true);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_RejectsAFieldNameInUse()
    {
        var signed = PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options with { FieldName = "Prüfer" });

        var error = Assert.Throws<ArgumentException>(
            () => PdfSigner.Sign(signed, TestCertificates.Rsa, Options with { FieldName = "Prüfer" }));

        Assert.Equal("options", error.ParamName);
    }

    [Theory]
    [Spec("SIG-001/R2")]
    [InlineData("")]
    [InlineData("a.b")]
    public void Sign_RejectsAnInvalidFieldName(string name)
    {
        var error = Assert.Throws<ArgumentException>(
            () => PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options with { FieldName = name }));

        Assert.Equal("options", error.ParamName);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_ReservesTheRequestedSizeAndFailsWhenItIsTooSmall()
    {
        var signed = PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options with { ReservedSignatureBytes = 3000 });

        var signature = SignedPdf.Read(signed);
        Assert.Equal((2 * 3000) + 2, signature.ContentsEnd - signature.ContentsStart);
        var error = Assert.Throws<InvalidOperationException>(
            () => PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options with { ReservedSignatureBytes = 500 }));
        Assert.Contains(nameof(SignatureOptions.ReservedSignatureBytes), error.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options with { ReservedSignatureBytes = 0 }));
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_IncludesTheCertificateChain()
    {
        using var issuer = TestCertificates.CreateRsa("CN=SmartPdf Intermediate");

        var cms = SignedPdf.Read(PdfSigner.Sign(
            SamplePdf.Create(), TestCertificates.Rsa, Options with { CertificateChain = [issuer] })).Decode();

        Assert.Equal(
            new[] { issuer.Thumbprint, TestCertificates.Rsa.Thumbprint }.Order(StringComparer.Ordinal),
            cms.Certificates.Cast<X509Certificate2>().Select(static c => c.Thumbprint).Order(StringComparer.Ordinal));
    }

    [Theory]
    [Spec("SIG-001/R2")]
    [InlineData(PdfVersion.Pdf17, true)]
    [InlineData(PdfVersion.Pdf20, false)]
    public void Sign_DeclaresTheExtensionOnlyForPdf17(PdfVersion version, bool declared)
    {
        var signed = PdfSigner.Sign(SamplePdf.Create(version), TestCertificates.Rsa, Options);

        Assert.Equal(
            declared,
            Object(signed, 1).Contains(
                "/Extensions << /ESIC << /BaseVersion /1.7 /ExtensionLevel 2 >> >>", StringComparison.Ordinal));
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_KeepsExistingExtensions()
    {
        var original = SamplePdf.Create(extendCatalog: static (_, catalog) => catalog["Extensions"] = new CosDictionary
        {
            ["ADBE"] = new CosDictionary { ["BaseVersion"] = new CosName("1.7"), ["ExtensionLevel"] = new CosInteger(8) },
        });

        var catalog = Object(PdfSigner.Sign(original, TestCertificates.Rsa, Options), 1);

        Assert.Contains("/ADBE << /BaseVersion /1.7 /ExtensionLevel 8 >>", catalog, StringComparison.Ordinal);
        Assert.Contains("/ESIC << /BaseVersion /1.7 /ExtensionLevel 2 >>", catalog, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("SIG-001/R2")]
    public void Sign_WithRsaIsDeterministic()
    {
        var first = PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options);
        var second = PdfSigner.Sign(SamplePdf.Create(), TestCertificates.Rsa, Options);

        Assert.Equal(first.Bytes.ToArray(), second.Bytes.ToArray());
    }

    private static CosDictionary Form(CosWriter writer)
    {
        var field = writer.WriteObject(new CosDictionary { ["FT"] = new CosName("Tx"), ["T"] = CosString.FromText("name") });
        return new CosDictionary
        {
            ["Fields"] = new CosArray { field },
            ["DR"] = new CosDictionary { ["Font"] = new CosDictionary() },
        };
    }

    // The newest definition of an object.
    private static string Object(CosRevision revision, int number)
    {
        var text = CosText.Latin1(revision.Bytes);
        var start = text.LastIndexOf($"\n{number} 0 obj\n", StringComparison.Ordinal);
        Assert.True(start >= 0, $"Object {number} is missing.");
        return text[start..text.IndexOf("\nendobj\n", start, StringComparison.Ordinal)];
    }
}
