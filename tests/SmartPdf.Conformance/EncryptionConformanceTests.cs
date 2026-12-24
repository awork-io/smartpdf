using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class EncryptionConformanceTests
{
    private const string Xmp = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">clear title</x:xmpmeta>";

    private static readonly byte[] Seed = [.. Enumerable.Range(0, 32).Select(static i => (byte)i)];

    // Every byte value, so that no string syntax or padding case is missed.
    private static readonly byte[] AllBytes = [.. Enumerable.Range(0, 256).Select(static i => (byte)i)];

    // Larger than one Flate window and not a multiple of the AES block size.
    private static readonly byte[] LargeData = [.. Enumerable.Range(0, 100_003).Select(static i => (byte)((i * 31) + (i >> 9)))];

    [ValidatorFact("qpdf")]
    [Spec("COS-002/R4")]
    public void EncryptedDocument_PassesQpdfCheckWithEitherPassword()
    {
        (string User, string? Owner)[] cases = [("user", "owner"), ("", "owner"), ("user", null), ("päss wörd €", "öwner")];
        foreach (var (user, owner) in cases)
        {
            var revision = Create(new PdfEncryption { Seed = Seed, UserPassword = user, OwnerPassword = owner });

            PdfValidators.WithFile(revision, path =>
            {
                AssertQpdfCheck(path, user);
                if (owner is not null)
                {
                    AssertQpdfCheck(path, owner);
                }
            });
        }
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-002/R4")]
    public void QpdfDecrypt_RecoversTheExactContent()
    {
        foreach (var encryptMetadata in (bool[])[true, false])
        {
            var revision = Create(new PdfEncryption
            {
                Seed = Seed,
                UserPassword = "user",
                OwnerPassword = "owner",
                EncryptMetadata = encryptMetadata,
            });
            var raw = Encoding.Latin1.GetString(revision.Bytes.Span);
            Assert.Equal(!encryptMetadata, raw.Contains(Xmp, StringComparison.Ordinal));
            Assert.DoesNotContain("secret", raw, StringComparison.Ordinal);

            foreach (var password in (string[])["user", "owner"])
            {
                Decrypt(revision, password, static document =>
                {
                    var trailer = document.GetProperty("trailer").GetProperty("value");
                    Assert.False(trailer.TryGetProperty("/Encrypt", out _));
                    var catalog = Resolve(document, trailer.GetProperty("/Root"));
                    var probe = Resolve(document, catalog.GetProperty("/Probe"));

                    Assert.Equal("u:secret text", probe.GetProperty("/Text").GetString());
                    Assert.Equal("u:", probe.GetProperty("/Empty").GetString());
                    Assert.Equal("b:" + Convert.ToHexStringLower(AllBytes), probe.GetProperty("/Bytes").GetString());
                    Assert.Equal(LargeData, StreamData(document, probe.GetProperty("/Large")));
                    Assert.Empty(StreamData(document, probe.GetProperty("/EmptyStream")));
                    Assert.Equal(Xmp, Encoding.UTF8.GetString(StreamData(document, catalog.GetProperty("/Metadata"))));

                    var pages = Resolve(document, catalog.GetProperty("/Pages"));
                    var page = Resolve(document, pages.GetProperty("/Kids")[0]);
                    Assert.Equal(SamplePdf.Content, Encoding.ASCII.GetString(StreamData(document, page.GetProperty("/Contents"))));
                });
            }
        }
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-002/R4")]
    public void WrongOrMissingPassword_IsRejected()
    {
        var revision = Create(new PdfEncryption { Seed = Seed, UserPassword = "user", OwnerPassword = "owner" });

        PdfValidators.WithFile(revision, path =>
        {
            string[][] commands =
            [
                ["--check", "--password=wrong", path],
                ["--check", path],
                ["--decrypt", "--password=wrong", path, path + ".out"],
            ];
            foreach (var arguments in commands)
            {
                var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("qpdf"), arguments);

                Assert.True(exitCode == 2, output + error);
                Assert.Contains("invalid password", error, StringComparison.Ordinal);
            }

            Assert.False(File.Exists(path + ".out"));
        });
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-002/R4")]
    public void EncryptedIncrementalUpdate_PassesQpdfCheck()
    {
        var transform = new CosEncryptionTransform(new PdfEncryption { Seed = Seed, UserPassword = "user" });
        var original = SamplePdf.Create(PdfVersion.Pdf20, transform: transform);
        var writer = CosWriter.CreateIncrementalUpdate(original, transform);
        writer.WriteObject(new CosIndirectReference(1), new CosDictionary
        {
            ["Type"] = new CosName("Catalog"),
            ["Pages"] = new CosIndirectReference(2),
            ["Lang"] = new CosString("de"u8.ToArray()),
        });
        var updated = writer.Finish();

        PdfValidators.WithFile(updated, static path => AssertQpdfCheck(path, "user"));
        Decrypt(updated, "user", static document =>
        {
            var catalog = Resolve(document, document.GetProperty("trailer").GetProperty("value").GetProperty("/Root"));
            Assert.Equal("u:de", catalog.GetProperty("/Lang").GetString());
        });
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-002/R5")]
    public void QpdfShowsRevision6Aes256AndTheConfiguredPermissions()
    {
        PdfPermissions[] sets =
        [
            PdfPermissions.None,
            PdfPermissions.Print,
            PdfPermissions.PrintHighResolution,
            PdfPermissions.Print | PdfPermissions.PrintHighResolution,
            PdfPermissions.Modify,
            PdfPermissions.Copy,
            PdfPermissions.Annotate,
            PdfPermissions.FillForms,
            PdfPermissions.Accessibility,
            PdfPermissions.Assemble,
            PdfPermissions.Modify | PdfPermissions.Annotate | PdfPermissions.FillForms | PdfPermissions.Assemble,
            PdfPermissions.All,
        ];
        foreach (var permissions in sets)
        {
            var revision = Create(new PdfEncryption
            {
                Seed = Seed,
                UserPassword = "user",
                OwnerPassword = "owner",
                Permissions = permissions,
            });

            PdfValidators.WithFile(revision, path => AssertEncryption(path, permissions));
        }
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-002/R4")]
    public void RenderedDocument_IsEncryptedAndDecryptsWithQpdf()
    {
        var encryption = new PdfEncryption { Seed = Seed, UserPassword = "user", OwnerPassword = "owner" };
        var result = RenderReport(encryption);

        Assert.StartsWith("%PDF-2.0", Encoding.Latin1.GetString(result.Pdf.Span), StringComparison.Ordinal);
        Assert.Equal(result.Pdf.ToArray(), RenderReport(encryption).Pdf.ToArray());
        PdfValidators.WithFile(result.Revision!, static path =>
        {
            AssertQpdfCheck(path, "user");
            AssertQpdfCheck(path, "owner");

            var decrypted = path + ".decrypted.pdf";
            try
            {
                var (exitCode, output, error) = ValidatorToolchain.Run(
                    PdfValidators.Tool("qpdf"), "--decrypt", "--password=user", path, decrypted);
                Assert.True(exitCode == 0, output + error);

                (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("qpdf"), "--check", decrypted);
                Assert.True(exitCode == 0, output + error);

                // Uncompressed content streams show that the pages came through decryption.
                (exitCode, output, error) = ValidatorToolchain.Run(
                    PdfValidators.Tool("qpdf"), "--json=2", "--json-key=qpdf", "--json-stream-data=inline", decrypted);
                Assert.True(exitCode == 0, error);
                using var json = JsonDocument.Parse(output);
                var objects = json.RootElement.GetProperty("qpdf")[1];
                Assert.False(objects.GetProperty("trailer").GetProperty("value").TryGetProperty("/Encrypt", out _));
            }
            finally
            {
                File.Delete(decrypted);
            }
        });
    }

    [ValidatorFact("pdftotext")]
    [Spec("COS-002/R4")]
    public void RenderedDocument_KeepsItsText()
    {
        var result = RenderReport(new PdfEncryption { Seed = Seed, UserPassword = "user" });

        PdfValidators.WithFile(result.Revision!, static path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-upw", "user", path, "-");

            Assert.True(exitCode == 0, error);
            Assert.Contains("Confidential report", output, StringComparison.Ordinal);
            Assert.Contains("Second page", output, StringComparison.Ordinal);
        });
    }

    [ValidatorFact("verapdf")]
    [Spec("COS-002/R4")]
    public void RenderedPdfUA2Document_StaysCompliantWhenEncrypted()
    {
        var result = RenderReport(
            new PdfEncryption { Seed = Seed, UserPassword = "user" }, ConformanceProfile.PdfUA2);

        PdfValidators.WithFile(result.Revision!, static path =>
        {
            var (_, output, error) = ValidatorToolchain.Run(
                PdfValidators.Tool("verapdf"), "--flavour", "ua2", "--password", "user", "--format", "mrr", path);

            var report = XDocument.Parse(output).Descendants("validationReport").SingleOrDefault();
            Assert.True(report is not null, "veraPDF did not validate the file: " + output + error);
            Assert.True((int)report.Element("details")!.Attribute("passedRules")! > 0, output);
            Assert.True((bool)report.Attribute("isCompliant")!, output);
        });
    }

    private static RenderResult RenderReport(PdfEncryption encryption, params ConformanceProfile[] profiles)
    {
        var document = new PdfDocument
        {
            Title = "Confidential",
            Language = "en",
            Conformance = [.. profiles],
            Sections =
            [
                new Section
                {
                    Content =
                    [
                        new Heading(1, "Confidential report"),
                        new Paragraph("Only for the board."),
                        new PageBreak(),
                        new Paragraph("Second page"),
                    ],
                },
            ],
        };
        var result = SmartPdfRenderer.Render(
            document, new RenderOptions { DefaultFont = TestFonts.NotoSans, Encryption = encryption });

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Layout.Pages.Count);
        return result;
    }

    private static void AssertEncryption(string path, PdfPermissions permissions)
    {
        var (exitCode, output, error) = ValidatorToolchain.Run(
            PdfValidators.Tool("qpdf"), "--show-encryption", "--password=owner", path);
        Assert.True(exitCode == 0, error);
        var lines = output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        string Allowed(PdfPermissions required) => permissions.HasFlag(required) ? "allowed" : "not allowed";
        string[] expected =
        [
            "R = 6",
            "Supplied password is owner password",
            "extract for accessibility: allowed",
            $"extract for any purpose: {Allowed(PdfPermissions.Copy)}",
            $"print low resolution: {Allowed(PdfPermissions.Print)}",
            $"print high resolution: {Allowed(PdfPermissions.Print | PdfPermissions.PrintHighResolution)}",
            $"modify document assembly: {Allowed(PdfPermissions.Assemble)}",
            $"modify forms: {Allowed(PdfPermissions.FillForms)}",
            $"modify annotations: {Allowed(PdfPermissions.Annotate)}",
            $"modify other: {Allowed(PdfPermissions.Modify)}",
            "stream encryption method: AESv3",
            "string encryption method: AESv3",
            "file encryption method: AESv3",
        ];
        foreach (var line in expected)
        {
            Assert.Contains(line, lines);
        }

        // --show-encryption does not print V or the key length.
        (exitCode, output, error) = ValidatorToolchain.Run(
            PdfValidators.Tool("qpdf"), "--json=2", "--json-key=encrypt", "--password=owner", path);
        Assert.True(exitCode == 0, error);
        using var json = JsonDocument.Parse(output);
        var parameters = json.RootElement.GetProperty("encrypt").GetProperty("parameters");
        Assert.Equal(5, parameters.GetProperty("V").GetInt32());
        Assert.Equal(6, parameters.GetProperty("R").GetInt32());
        Assert.Equal(256, parameters.GetProperty("bits").GetInt32());

        // Reserved bits 7-8 and 13-32 are set, and PDF 2.0 sets the accessibility bit (10).
        Assert.Equal(unchecked((int)0xFFFFF2C0) | (int)permissions, parameters.GetProperty("P").GetInt32());
    }

    private static CosRevision Create(PdfEncryption encryption) => SamplePdf.Create(
        PdfVersion.Pdf20,
        (writer, catalog) =>
        {
            var metadata = new CosStream(Encoding.UTF8.GetBytes(Xmp));
            metadata.Dictionary["Type"] = new CosName("Metadata");
            metadata.Dictionary["Subtype"] = new CosName("XML");
            catalog["Metadata"] = writer.WriteObject(metadata);
            catalog["Probe"] = writer.WriteObject(new CosDictionary
            {
                ["Text"] = new CosString("secret text"u8.ToArray()),
                ["Empty"] = new CosString(ReadOnlyMemory<byte>.Empty),
                ["Bytes"] = new CosString(AllBytes),
                ["Large"] = writer.WriteObject(new CosStream(LargeData, CosStreamCompression.Flate)),
                ["EmptyStream"] = writer.WriteObject(new CosStream(ReadOnlyMemory<byte>.Empty)),
            });
        },
        new CosEncryptionTransform(encryption));

    private static void AssertQpdfCheck(string path, string password)
    {
        var (exitCode, output, error) = ValidatorToolchain.Run(
            PdfValidators.Tool("qpdf"), "--check", "--password=" + password, path);

        Assert.True(exitCode == 0, output + error);
        Assert.DoesNotContain("WARNING", output + error, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Runs <c>qpdf --decrypt</c> and passes the objects of the decrypted file to <paramref name="assert"/>.</summary>
    private static void Decrypt(CosRevision revision, string password, Action<JsonElement> assert) =>
        PdfValidators.WithFile(revision, path =>
        {
            var decrypted = path + ".decrypted.pdf";
            try
            {
                var (exitCode, output, error) = ValidatorToolchain.Run(
                    PdfValidators.Tool("qpdf"), "--decrypt", "--password=" + password, path, decrypted);
                Assert.True(exitCode == 0, output + error);

                (exitCode, output, error) = ValidatorToolchain.Run(
                    PdfValidators.Tool("qpdf"), "--json=2", "--json-key=qpdf", "--json-stream-data=inline", decrypted);
                Assert.True(exitCode == 0, error);
                using var json = JsonDocument.Parse(output);
                assert(json.RootElement.GetProperty("qpdf")[1]);
            }
            finally
            {
                File.Delete(decrypted);
            }
        });

    private static JsonElement Resolve(JsonElement document, JsonElement reference) =>
        document.GetProperty("obj:" + reference.GetString()).GetProperty("value");

    private static byte[] StreamData(JsonElement document, JsonElement reference)
    {
        var stream = document.GetProperty("obj:" + reference.GetString()).GetProperty("stream");
        var data = stream.GetProperty("data").GetBytesFromBase64();

        // qpdf may keep the Flate filter when it rewrites the file.
        if (!stream.GetProperty("dict").TryGetProperty("/Filter", out _))
        {
            return data;
        }

        using var inflated = new MemoryStream();
        using (var zlib = new System.IO.Compression.ZLibStream(new MemoryStream(data), System.IO.Compression.CompressionMode.Decompress))
        {
            zlib.CopyTo(inflated);
        }

        return inflated.ToArray();
    }
}
