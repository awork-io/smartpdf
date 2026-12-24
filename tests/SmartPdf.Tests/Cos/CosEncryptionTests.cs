using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using UglyToad.PdfPig;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class CosEncryptionTests
{
    private static readonly byte[] Seed = [.. Enumerable.Range(0, 32).Select(static i => (byte)i)];

    [Theory]
    [Spec("COS-002/R2")]
    [InlineData("user", "owner")]
    [InlineData("", "owner")]
    [InlineData("päss wörd €", "öwner")]
    public void UserAndOwnerPasswords_RecoverTheSameFileKey(string user, string owner)
    {
        var pdf = Encrypted(new PdfEncryption { Seed = Seed, UserPassword = user, OwnerPassword = owner });

        var fromUser = R6Reader.FileKey(pdf, user);
        var fromOwner = R6Reader.FileKey(pdf, owner);

        Assert.NotNull(fromUser);
        Assert.Equal(32, fromUser.Length);
        Assert.Equal(fromUser, fromOwner);
        Assert.Null(R6Reader.FileKey(pdf, "wrong"));
    }

    [Fact]
    [Spec("COS-002/R2")]
    public void Passwords_AreTruncatedTo127Bytes()
    {
        var password = new string('a', 127);
        var pdf = Encrypted(new PdfEncryption { Seed = Seed, UserPassword = password + "ignored" });

        Assert.NotNull(R6Reader.FileKey(pdf, password));
        Assert.Null(R6Reader.FileKey(pdf, password[..126]));
    }

    [Fact]
    [Spec("COS-002/R2")]
    public void WithoutAnOwnerPassword_NeitherTheEmptyNorTheUserPasswordIsTheOwner()
    {
        var pdf = Encrypted(new PdfEncryption { Seed = Seed, UserPassword = "user" });
        var u = R6Reader.Entry(pdf, "U");

        Assert.Null(R6Reader.FileKey(pdf, string.Empty));
        Assert.NotNull(R6Reader.FileKey(pdf, "user"));

        // The same salts with the user password as owner password would give a different /O.
        var sameAsUser = Encrypted(new PdfEncryption { Seed = Seed, UserPassword = "user", OwnerPassword = "user" });
        Assert.NotEqual(R6Reader.Entry(sameAsUser, "O")[..32], R6Reader.Entry(pdf, "O")[..32]);
        Assert.Equal(48, u.Length);
    }

    [Fact]
    [Spec("COS-002/R2")]
    public void EncryptionDictionary_DeclaresRevision6WithAesv3()
    {
        var pdf = Encrypted(new PdfEncryption { Seed = Seed });

        Assert.Contains("<< /Filter /Standard /V 5 /R 6 /Length 256 ", pdf, StringComparison.Ordinal);
        Assert.Contains(
            "/CF << /StdCF << /CFM /AESV3 /AuthEvent /DocOpen /Length 32 >> >> /StmF /StdCF /StrF /StdCF ",
            pdf,
            StringComparison.Ordinal);
        Assert.Contains("/P -4 ", pdf, StringComparison.Ordinal);
        Assert.Contains("/EncryptMetadata true", pdf, StringComparison.Ordinal);
        Assert.Equal(48, R6Reader.Entry(pdf, "U").Length);
        Assert.Equal(48, R6Reader.Entry(pdf, "O").Length);
        Assert.Equal(32, R6Reader.Entry(pdf, "UE").Length);
        Assert.Equal(32, R6Reader.Entry(pdf, "OE").Length);
        Assert.Equal(16, R6Reader.Entry(pdf, "Perms").Length);
    }

    [Theory]
    [Spec("COS-002/R2")]
    [InlineData(PdfPermissions.None, true, -3392)]
    [InlineData(PdfPermissions.Print | PdfPermissions.Copy, true, -3372)]
    [InlineData(PdfPermissions.All, false, -4)]
    [InlineData((PdfPermissions)(-1), true, -4)]
    public void Perms_EncryptThePermissionsAndTheMetadataFlag(PdfPermissions permissions, bool encryptMetadata, int p)
    {
        var pdf = Encrypted(new PdfEncryption { Seed = Seed, Permissions = permissions, EncryptMetadata = encryptMetadata });

        var perms = R6Reader.DecryptPerms(R6Reader.FileKey(pdf, string.Empty)!, pdf);

        Assert.Contains($"/P {p} ", pdf, StringComparison.Ordinal);
        Assert.Equal(p, BinaryPrimitives.ReadInt32LittleEndian(perms));
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF], perms[4..8]);
        Assert.Equal(encryptMetadata ? (byte)'T' : (byte)'F', perms[8]);
        Assert.Equal("adb"u8.ToArray(), perms[9..12]);
    }

    [Fact]
    [Spec("COS-002/R2")]
    public void Output_IsDeterministicForTheSameSeedOnly()
    {
        var encryption = new PdfEncryption { Seed = Seed, UserPassword = "user" };
        var other = new PdfEncryption { Seed = (byte[])[.. Seed.Reverse()], UserPassword = "user" };
        var transform = new CosEncryptionTransform(encryption);

        var first = SamplePdf.Create(PdfVersion.Pdf20, transform: transform).Bytes.ToArray();

        Assert.Equal(first, SamplePdf.Create(PdfVersion.Pdf20, transform: transform).Bytes.ToArray());
        Assert.Equal(first, SamplePdf.Create(PdfVersion.Pdf20, transform: new CosEncryptionTransform(encryption)).Bytes.ToArray());
        Assert.NotEqual(first, SamplePdf.Create(PdfVersion.Pdf20, transform: new CosEncryptionTransform(other)).Bytes.ToArray());
    }

    [Fact]
    [Spec("COS-002/R2")]
    public void AReusedSeed_DoesNotShareTheFileKeyAcrossPasswords()
    {
        var first = Encrypted(new PdfEncryption { Seed = Seed, UserPassword = "one" });
        var second = Encrypted(new PdfEncryption { Seed = Seed, UserPassword = "two" });

        Assert.NotEqual(R6Reader.FileKey(first, "one"), R6Reader.FileKey(second, "two"));
    }

    [Fact]
    [Spec("COS-002/R2")]
    public void ShortSeeds_AreRejected() =>
        Assert.Throws<ArgumentException>(() => new CosEncryptionTransform(new PdfEncryption { Seed = new byte[31] }));

    [Fact]
    [Spec("COS-002/R3")]
    public void StringsAndStreams_AreEncryptedAndDecryptToTheOriginalBytes()
    {
        var data = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("stream secret ", 20)));
        var pdf = Write(
            new PdfEncryption { Seed = Seed },
            writer =>
            {
                var stream = new CosStream(data);
                stream.Dictionary["Desc"] = new CosString("dictionary secret"u8.ToArray());
                writer.WriteObject(stream);
                return new CosDictionary
                {
                    ["A"] = new CosString("string secret"u8.ToArray()),
                    ["B"] = new CosArray { new CosString("string secret"u8.ToArray()) },
                    ["C"] = new CosString(ReadOnlyMemory<byte>.Empty, CosStringFormat.Literal),
                };
            });
        var key = R6Reader.FileKey(pdf, string.Empty)!;

        Assert.DoesNotContain("secret", pdf, StringComparison.Ordinal);
        Assert.Equal("string secret"u8.ToArray(), R6Reader.Decrypt(key, Hex(pdf, "/A <")));
        Assert.Equal("string secret"u8.ToArray(), R6Reader.Decrypt(key, Hex(pdf, "/B [<")));
        Assert.Equal("dictionary secret"u8.ToArray(), R6Reader.Decrypt(key, Hex(pdf, "/Desc <")));
        Assert.Equal(data, R6Reader.Decrypt(key, StreamData(pdf, "/Desc ")));

        // /C is a literal string: 16 bytes of IV and one block of padding, escaped.
        Assert.Contains("/C (", pdf, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("COS-002/R3")]
    public void TheTrailerReferencesAnUnencryptedEncryptionDictionary()
    {
        var pdf = Encrypted(new PdfEncryption { Seed = Seed });

        var reference = Regex.Match(pdf, @"/Encrypt (\d+) 0 R").Groups[1].Value;
        Assert.Contains($"{reference} 0 obj\n<< /Filter /Standard ", pdf, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(pdf, "/Filter /Standard"));
        Assert.Matches(@"/ID \[<[0-9A-F]{32}> <[0-9A-F]{32}>\]", pdf);
    }

    [Theory]
    [Spec("COS-002/R3")]
    [InlineData(true)]
    [InlineData(false)]
    public void MetadataStreams_StayReadableOnlyWhenNotEncrypted(bool encryptMetadata)
    {
        var pdf = Write(
            new PdfEncryption { Seed = Seed, EncryptMetadata = encryptMetadata },
            writer =>
            {
                var metadata = new CosStream("<x:xmpmeta>title</x:xmpmeta>"u8.ToArray());
                metadata.Dictionary["Type"] = new CosName("Metadata");
                return new CosDictionary { ["Metadata"] = writer.WriteObject(metadata) };
            });

        Assert.Equal(!encryptMetadata, pdf.Contains("<x:xmpmeta>", StringComparison.Ordinal));
    }

    [Fact]
    [Spec("COS-002/R3")]
    public void Encryption_RequiresPdf20() =>
        Assert.Throws<ArgumentException>(
            () => new CosWriter(PdfVersion.Pdf17, new CosEncryptionTransform(new PdfEncryption { Seed = Seed })));

    [Fact]
    [Spec("COS-002/R3")]
    public void IncrementalUpdate_KeepsTheEncryptionAndNeedsTheSameTransform()
    {
        var transform = new CosEncryptionTransform(new PdfEncryption { Seed = Seed });
        var original = SamplePdf.Create(PdfVersion.Pdf20, transform: transform);
        var plain = SamplePdf.Create(PdfVersion.Pdf20);

        var writer = CosWriter.CreateIncrementalUpdate(original, transform);
        writer.WriteObject(new CosDictionary { ["A"] = new CosString("added secret"u8.ToArray()) });
        var updated = CosText.Latin1(writer.Finish().Bytes);

        Assert.Single(Regex.Matches(updated, "/Filter /Standard"));
        Assert.Equal(2, Regex.Count(updated, "/Encrypt "));
        Assert.DoesNotContain("added secret", updated, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => CosWriter.CreateIncrementalUpdate(original));
        Assert.Throws<ArgumentException>(() => CosWriter.CreateIncrementalUpdate(
            original, new CosEncryptionTransform(new PdfEncryption { Seed = Seed })));
        Assert.Throws<ArgumentException>(() => CosWriter.CreateIncrementalUpdate(plain, transform));
    }

    // PdfPig is an independent reader. It rejects a 2.0 header in strict mode.
    [Theory]
    [Spec("COS-002/R4")]
    [InlineData("user")]
    [InlineData("owner")]
    public void EncryptedDocument_OpensWithEitherPassword(string password)
    {
        var bytes = EncryptedSample();

        using var document = PdfDocument.Open(bytes, new ParsingOptions { Password = password, UseLenientParsing = true });

        Assert.True(document.IsEncrypted);
        Assert.Equal(1, document.NumberOfPages);
        Assert.Equal(3, document.GetPage(1).Operations.Count);
    }

    [Fact]
    [Spec("COS-002/R4")]
    public void EncryptedDocument_RejectsAWrongPassword()
    {
        var bytes = EncryptedSample();

        Assert.ThrowsAny<Exception>(
            () => PdfDocument.Open(bytes, new ParsingOptions { Password = "wrong", UseLenientParsing = true }));
    }

    private static byte[] EncryptedSample()
    {
        var transform = new CosEncryptionTransform(
            new PdfEncryption { Seed = Seed, UserPassword = "user", OwnerPassword = "owner" });
        return SamplePdf.Create(PdfVersion.Pdf20, transform: transform).Bytes.ToArray();
    }

    private static string Encrypted(PdfEncryption encryption) =>
        CosText.Latin1(SamplePdf.Create(PdfVersion.Pdf20, transform: new CosEncryptionTransform(encryption)).Bytes);

    private static string Write(PdfEncryption encryption, Func<CosWriter, CosDictionary> catalog)
    {
        var writer = new CosWriter(PdfVersion.Pdf20, new CosEncryptionTransform(encryption));
        var root = writer.WriteObject(catalog(writer));
        return CosText.Latin1(writer.Finish(new CosDictionary { ["Root"] = root }).Bytes);
    }

    private static byte[] Hex(string pdf, string prefix)
    {
        var start = pdf.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length;
        return Convert.FromHexString(pdf[start..pdf.IndexOf('>', start)]);
    }

    private static byte[] StreamData(string pdf, string afterMarker)
    {
        var from = pdf.IndexOf(afterMarker, StringComparison.Ordinal);
        var length = Regex.Match(pdf[from..], @"/Length (\d+)").Groups[1].Value;
        var start = pdf.IndexOf("stream\n", from, StringComparison.Ordinal) + "stream\n".Length;
        return CosText.Bytes(pdf.Substring(start, int.Parse(length, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
