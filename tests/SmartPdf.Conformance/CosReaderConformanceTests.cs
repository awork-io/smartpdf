using System.Globalization;
using System.Text;
using System.Text.Json;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Signatures;
using SmartPdf.Tests;
using SmartPdf.Tests.Showcase;
using SmartPdf.Tests.Signatures;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>
/// <see cref="CosReader"/> against qpdf: files qpdf rewrote with its own cross-reference and object streams, and
/// every object, page and content stream compared with what qpdf reads.
/// </summary>
public sealed class CosReaderConformanceTests
{
    /// <summary>qpdf arguments of each form; <c>null</c> keeps the file as SmartPdf wrote it.</summary>
    private static readonly string[]?[] Rewrites =
    [
        null,
        ["--object-streams=generate"],
        ["--linearize"],
        ["--linearize", "--object-streams=generate"],
        ["--object-streams=disable", "--compress-streams=y", "--recompress-flate"],
    ];

    [ValidatorFact("qpdf")]
    [Spec("COS-003/R2")]
    [Spec("COS-003/R5")]
    public void Showcases_OpenInEveryFormQpdfWrites()
    {
        foreach (var render in new[] { Invoice(), Report() })
        {
            foreach (var rewrite in Rewrites)
            {
                WithRewrite(render.Pdf, rewrite, (path, bytes) =>
                {
                    if (rewrite?.Contains("--object-streams=generate") == true)
                    {
                        var raw = Encoding.Latin1.GetString(bytes);
                        Assert.Contains("/ObjStm", raw, StringComparison.Ordinal);
                        Assert.Contains("/XRef", raw, StringComparison.Ordinal);
                    }

                    var document = Open(bytes);

                    Assert.Equal(2, document.Pages.Count);
                    foreach (var (page, laidOut) in document.Pages.Zip(render.Layout.Pages))
                    {
                        Assert.NotNull(page.MediaBox);
                        Assert.Equal(laidOut.Width, page.MediaBox.Value.Width, 3);
                        Assert.Equal(laidOut.Height, page.MediaBox.Value.Height, 3);
                        var fonts = Assert.IsType<CosDictionary>(document.Resolve(page.Resources["Font"]));
                        Assert.NotEmpty(fonts);
                        Assert.All(fonts, font => Assert.Equal(
                            new CosName("Font"),
                            Assert.IsType<CosDictionary>(document.Resolve(font.Value))["Type"]));
                        Assert.NotEmpty(page.Contents);
                    }

                    AssertAgreesWithQpdf(document, path);
                });
            }
        }
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-003/R5")]
    public void SignedAndUpdatedDocuments_ResolveTheLatestRevision()
    {
        var original = Invoice().Revision!;
        var signed = PdfSigner.Sign(
            PdfSigner.Sign(original, TestCertificates.Rsa, Signature("First")),
            TestCertificates.Ecdsa,
            Signature("Second"));

        // A further update that rotates the second page.
        var page = Open(signed.Bytes.ToArray()).Pages[1];
        var rotated = new CosDictionary();
        foreach (var (key, value) in page.Dictionary)
        {
            rotated[key] = value;
        }

        rotated["Rotate"] = new CosInteger(90);
        var writer = CosWriter.CreateIncrementalUpdate(signed);
        writer.WriteObject(page.Reference, rotated);
        var updated = writer.Finish().Bytes.ToArray();

        foreach (var rewrite in Rewrites)
        {
            WithRewrite(updated, rewrite, (path, bytes) =>
            {
                var document = Open(bytes);

                Assert.Equal([0, 90], document.Pages.Select(static p => p.Rotate));
                var form = Assert.IsType<CosDictionary>(document.Resolve(document.Root["AcroForm"]));
                Assert.Equal(2, Assert.IsType<CosArray>(document.Resolve(form["Fields"])).Count);
                AssertAgreesWithQpdf(document, path);
            });
        }
    }

    [ValidatorFact("mutool")]
    [Spec("COS-003/R5")]
    public void MuPdfRewrite_Opens()
    {
        PdfValidators.WithFile(Invoice().Revision!, path =>
        {
            var output = path + ".mutool.pdf";
            try
            {
                var (exitCode, stdOut, stdErr) = ValidatorToolchain.Run(PdfValidators.Tool("mutool"), "clean", "-gggg", "-z", path, output);
                Assert.True(exitCode == 0, stdOut + stdErr);

                Assert.Equal(2, Open(File.ReadAllBytes(output)).Pages.Count);
            }
            finally
            {
                File.Delete(output);
            }
        });
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-003/R5")]
    public void QpdfEncryptedFiles_AreRejected()
    {
        foreach (var bits in new[] { "128", "256" })
        {
            string[] arguments = ["--allow-weak-crypto", "--encrypt", "", "owner", bits, "--"];
            WithRewrite(Invoice().Pdf, arguments, static (path, bytes) =>
            {
                Assert.False(CosReader.TryOpen(bytes, out _, out var error));
                Assert.Contains("Encrypted", error, StringComparison.Ordinal);
            });
        }
    }

    private static CosDocument Open(byte[] bytes)
    {
        Assert.True(CosReader.TryOpen(bytes, out var document, out var error), error);
        return document;
    }

    private static RenderResult Invoice() => Rendered(SmartPdfRenderer.Render(InvoiceShowcase.Create(), InvoiceShowcase.Options));

    private static RenderResult Report() => Rendered(SmartPdfRenderer.RenderJson(
        File.ReadAllText(Path.Combine(RepositoryLayout.Root, "tests", "corpus", "executive-report.json")),
        InvoiceShowcase.Options));

    private static RenderResult Rendered(RenderResult result)
    {
        Assert.Empty(result.Diagnostics);
        return result;
    }

    private static SignatureOptions Signature(string reason) => new()
    {
        SigningTime = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero),
        Reason = reason,
    };

    private static void WithRewrite(ReadOnlyMemory<byte> pdf, string[]? arguments, Action<string, byte[]> action)
    {
        var directory = Directory.CreateTempSubdirectory("smartpdf-reader-");
        try
        {
            var path = Path.Combine(directory.FullName, "input.pdf");
            File.WriteAllBytes(path, pdf.ToArray());
            if (arguments is not null)
            {
                var output = Path.Combine(directory.FullName, "rewritten.pdf");
                var (exitCode, stdOut, stdErr) = ValidatorToolchain.Run(PdfValidators.Tool("qpdf"), [.. arguments, path, output]);
                Assert.True(exitCode == 0, stdOut + stdErr);
                path = output;
            }

            action(path, File.ReadAllBytes(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    // Every object and page that qpdf reports, with stream data decoded by both.
    private static void AssertAgreesWithQpdf(CosDocument document, string path)
    {
        var (exitCode, output, error) = ValidatorToolchain.Run(
            PdfValidators.Tool("qpdf"),
            "--json=2", "--json-key=qpdf", "--json-key=pages", "--json-stream-data=inline", "--decode-level=generalized", path);
        Assert.True(exitCode == 0, error);
        using var json = JsonDocument.Parse(output);

        var pages = json.RootElement.GetProperty("pages").EnumerateArray().ToArray();
        Assert.Equal(pages.Length, document.Pages.Count);
        foreach (var (expected, page) in pages.Zip(document.Pages))
        {
            Assert.Equal(expected.GetProperty("object").GetString(), page.Reference.ToString());
            var contents = expected.GetProperty("contents").EnumerateArray().Select(static c => c.GetString()!).ToArray();
            Assert.Equal(contents.Length, page.Contents.Count);
            foreach (var (reference, stream) in contents.Zip(page.Contents))
            {
                Assert.Same(document.GetObject(Reference(reference)), stream);
            }
        }

        var count = 0;
        foreach (var entry in json.RootElement.GetProperty("qpdf")[1].EnumerateObject())
        {
            if (!entry.Name.StartsWith("obj:", StringComparison.Ordinal))
            {
                continue;
            }

            count++;
            var reference = Reference(entry.Name[4..]);
            var actual = document.GetObject(reference);
            if (entry.Value.TryGetProperty("stream", out var stream))
            {
                var found = Assert.IsType<CosStream>(actual);
                var expected = stream.GetProperty("dict");

                // qpdf drops /Length, and /Filter and /DecodeParms of the streams it decoded.
                var decoded = !expected.TryGetProperty("/Filter", out _);
                var dictionary = new CosDictionary();
                foreach (var (key, value) in found.Dictionary)
                {
                    if (key.ToString() is not "Length" && !(decoded && key.ToString() is "Filter" or "DecodeParms"))
                    {
                        dictionary[key] = value;
                    }
                }

                AssertSame(expected, dictionary, entry.Name);
                var data = found.Data;
                if (decoded)
                {
                    Assert.True(document.TryDecodeStream(found, out data, out var reason), $"{entry.Name}: {reason}");
                }

                Assert.Equal(Convert.FromBase64String(stream.GetProperty("data").GetString()!), data.ToArray());
            }
            else
            {
                AssertSame(entry.Value.GetProperty("value"), actual, entry.Name);
            }
        }

        Assert.True(count > 10, $"qpdf listed only {count} objects.");
        AssertSame(
            json.RootElement.GetProperty("qpdf")[1].GetProperty("trailer").GetProperty("value").GetProperty("/Root"),
            document.Trailer["Root"],
            "trailer");
    }

    // qpdf writes "n g R".
    private static CosIndirectReference Reference(string text)
    {
        var parts = text.Split(' ');
        return new CosIndirectReference(int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    // Compares with the value syntax of qpdf's JSON version 2.
    private static void AssertSame(JsonElement expected, CosObject actual, string where)
    {
        switch (expected.ValueKind)
        {
            case JsonValueKind.Null:
                Assert.Same(CosNull.Instance, actual);
                break;
            case JsonValueKind.True or JsonValueKind.False:
                Assert.Same(CosBoolean.From(expected.GetBoolean()), actual);
                break;
            case JsonValueKind.Number:
                var number = actual switch
                {
                    CosInteger integer => integer.Value,
                    CosReal real => real.Value,
                    _ => throw new InvalidOperationException($"{where}: {actual.GetType().Name} is not a number."),
                };
                Assert.Equal(expected.GetDouble(), number, 9);
                break;
            case JsonValueKind.Array:
                var array = Assert.IsType<CosArray>(actual);
                Assert.Equal(expected.GetArrayLength(), array.Count);
                foreach (var (item, value) in expected.EnumerateArray().Zip(array))
                {
                    AssertSame(item, value, where);
                }

                break;
            case JsonValueKind.Object:
                var dictionary = Assert.IsType<CosDictionary>(actual);
                var keys = expected.EnumerateObject().Select(static p => p.Name[1..]).Order(StringComparer.Ordinal);
                Assert.Equal(keys, dictionary.Select(static e => e.Key.ToString()).Order(StringComparer.Ordinal));
                foreach (var property in expected.EnumerateObject())
                {
                    AssertSame(property.Value, dictionary[property.Name[1..]], where + property.Name);
                }

                break;
            default:
                var text = expected.GetString()!;
                if (text.StartsWith('/'))
                {
                    Assert.Equal(new CosName(text[1..]), actual);
                }
                else if (text.StartsWith("u:", StringComparison.Ordinal))
                {
                    var bytes = Assert.IsType<CosString>(actual).Bytes.Span;
                    var decoded = bytes.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF])
                        ? Encoding.BigEndianUnicode.GetString(bytes[2..])
                        : Encoding.Latin1.GetString(bytes);
                    Assert.Equal(text[2..], decoded);
                }
                else if (text.StartsWith("b:", StringComparison.Ordinal))
                {
                    Assert.Equal(text[2..], Convert.ToHexStringLower(Assert.IsType<CosString>(actual).Bytes.Span));
                }
                else
                {
                    Assert.Equal(Reference(text), actual);
                }

                break;
        }
    }
}
