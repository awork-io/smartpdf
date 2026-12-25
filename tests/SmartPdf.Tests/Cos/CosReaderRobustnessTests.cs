using System.Text;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class CosReaderRobustnessTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    [Fact]
    [Spec("COS-003/R4")]
    public Task TruncatedFiles_NeverThrow() => Run(static () =>
    {
        foreach (var seed in Seeds())
        {
            for (var length = 0; length < seed.Length; length++)
            {
                Exercise(seed[..length]);
            }
        }
    });

    [Fact]
    [Spec("COS-003/R4")]
    public Task MutatedFiles_NeverThrow() => Run(static () =>
    {
        // Fixed seed: a failure reproduces.
        var random = new Random(20261225);
        string[] tokens =
        [
            "0", "1", "3", "9", "-1", "99999999999", " 0 R", " R", "<<", ">>", "[", "]", "(", ")", "<", ">", "/", "#",
            "%", "obj", "endobj", "stream\n", "endstream", "xref", "trailer", "startxref", "/Prev ", "/Length ", "/Kids",
            "/Root 2 0 R", "/XRefStm ", "/Extends 5 0 R", "/N ", "/First ", "/W [0 0 0]", "/Index [0 999999999]",
            "/Columns 0", "/Predictor 12", "null", "\n",
        ];
        foreach (var seed in Seeds())
        {
            for (var iteration = 0; iteration < 3000; iteration++)
            {
                var bytes = new List<byte>(seed);
                for (var change = random.Next(1, 4); change > 0; change--)
                {
                    var at = random.Next(bytes.Count);
                    switch (random.Next(5))
                    {
                        case 0:
                            bytes[at] = (byte)random.Next(256);
                            break;
                        case 1:
                            bytes.RemoveRange(at, Math.Min(bytes.Count - at, random.Next(1, 40)));
                            break;
                        case 2:
                            bytes.InsertRange(at, Encoding.ASCII.GetBytes(tokens[random.Next(tokens.Length)]));
                            break;
                        case 3:
                            var token = Encoding.ASCII.GetBytes(tokens[random.Next(tokens.Length)]);
                            for (var i = 0; i < token.Length && at + i < bytes.Count; i++)
                            {
                                bytes[at + i] = token[i];
                            }

                            break;
                        default:
                            // A digit for a digit keeps the syntax and breaks numbers, offsets and references.
                            while (at < bytes.Count - 1 && bytes[at] is < (byte)'0' or > (byte)'9')
                            {
                                at++;
                            }

                            bytes[at] = (byte)('0' + random.Next(10));
                            break;
                    }
                }

                Exercise([.. bytes]);
            }
        }
    });

    [Theory]
    [Spec("COS-003/R4")]
    [InlineData("<< /Type /Pages /Kids [2 0 R] >>", "<< >>")]
    [InlineData("<< /Type /Pages /Kids [3 0 R] >>", "<< /Type /Pages /Kids [2 0 R] >>")]
    [InlineData("<< /Type /Pages /Kids [3 0 R 3 0 R] >>", "<< /Type /Page >>")]
    public void CyclicOrSharedPageTreeNodes_AreAnError(string root, string child)
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, root);
        pdf.Add(3, child);
        pdf.FinishTable();

        Assert.Contains("page tree", TestPdf.OpenError(pdf.ToArray()), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("COS-003/R4")]
    public void PageTreesDeeperThanTheLimit_AreAnError()
    {
        Assert.Single(TestPdf.Open(Chain(62)).Pages);
        Assert.Contains("page tree", TestPdf.OpenError(Chain(70)), StringComparison.Ordinal);

        static byte[] Chain(int nodes)
        {
            var pdf = new TestPdf();
            pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
            for (var number = 2; number < nodes + 2; number++)
            {
                pdf.Add(number, $"<< /Type /Pages /Kids [{number + 1} 0 R] >>");
            }

            pdf.Add(nodes + 2, "<< /Type /Page >>");
            pdf.FinishTable();
            return pdf.ToArray();
        }
    }

    [Theory]
    [Spec("COS-003/R4")]
    [InlineData("/Prev")]
    [InlineData("/XRefStm")]
    public void CyclicCrossReferences_AreAnError(string key)
    {
        var pdf = TestPdf.SinglePage();
        var table = pdf.Position;
        pdf.FinishTable($"/Root 1 0 R {key} {table}");

        Assert.Contains("cross-reference", TestPdf.OpenError(pdf.ToArray()), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("COS-003/R4")]
    public void MoreRevisionsThanTheLimit_AreAnError()
    {
        Assert.Single(TestPdf.Open(Revisions(256)).Pages);
        Assert.Contains("cross-reference", TestPdf.OpenError(Revisions(257)), StringComparison.Ordinal);

        static byte[] Revisions(int count)
        {
            var pdf = TestPdf.SinglePage();
            for (var i = 0; i < count; i++)
            {
                pdf.FinishTable();
            }

            return pdf.ToArray();
        }
    }

    [Fact]
    [Spec("COS-003/R4")]
    public void CyclesInReferencesLengthsAndExtends_End()
    {
        var pdf = TestPdf.SinglePage();
        pdf.Add(5, "6 0 R");
        pdf.Add(6, "5 0 R");
        pdf.Add(7, "<< /Length 7 0 R >> stream\nx\nendstream");
        pdf.Add(8, "<< /Length 9 0 R >> stream\nx\nendstream");
        pdf.Add(9, "<< /Length 8 0 R >> stream\nx\nendstream");
        pdf.AddObjectStream(10, [(20, "1")], "/Extends 11 0 R");
        pdf.AddObjectStream(11, [(21, "2")], "/Extends 10 0 R");

        // Object 22 is claimed by stream 10 but listed by neither, so the lookup walks the cycle.
        pdf.Compressed(22, stream: 10, index: 5);

        // An object stream that is its own container.
        pdf.Compressed(12, stream: 12, index: 0);
        pdf.Compressed(23, stream: 12, index: 0);
        pdf.FinishStream(13);

        var document = TestPdf.Open(pdf.ToArray());

        foreach (var number in new[] { 5, 7, 8, 9, 12, 22, 23 })
        {
            Assert.Same(CosNull.Instance, document.Resolve(new CosIndirectReference(number)));
        }

        Assert.IsType<CosInteger>(document.Resolve(new CosIndirectReference(20)));
    }

    [Fact]
    [Spec("COS-003/R4")]
    public void ChainsOfIndirectLengths_DoNotExhaustTheStack()
    {
        var pdf = TestPdf.SinglePage();
        for (var number = 5; number < 5000; number++)
        {
            pdf.Add(number, $"<< /Length {number + 1} 0 R >> stream\nx\nendstream");
        }

        pdf.FinishTable();
        var document = TestPdf.Open(pdf.ToArray());

        Assert.Same(CosNull.Instance, document.GetObject(new CosIndirectReference(5)));
    }

    [Fact]
    [Spec("COS-003/R4")]
    public void DecompressionBombs_AreStopped()
    {
        var bomb = TestPdf.Deflate(new byte[(64 << 20) + 1]);
        var pdf = TestPdf.SinglePage();
        pdf.AddStream(5, "/Filter /FlateDecode", bomb);
        pdf.AddStream(6, "/Type /ObjStm /N 1 /First 4 /Filter /FlateDecode", bomb);
        pdf.Compressed(7, stream: 6, index: 0);
        pdf.FinishStream(8);
        var document = TestPdf.Open(pdf.ToArray());

        Assert.False(document.TryDecodeStream((CosStream)document.GetObject(new CosIndirectReference(5)), out _, out var error));
        Assert.Contains("64 MB", error, StringComparison.Ordinal);
        Assert.Same(CosNull.Instance, document.GetObject(new CosIndirectReference(7)));
    }

    [Theory]
    [Spec("COS-003/R4")]
    [InlineData(new byte[] { 0x78, 0xBB, 0, 0, 0, 1, 3, 0 })]
    [InlineData(new byte[] { 0x78, 0x9C, 0xFF, 0xFF, 0xFF })]
    [InlineData(new byte[] { 1, 2, 3, 4 })]
    public void CorruptCompressedData_IsReported(byte[] data)
    {
        // The first case asks for a preset dictionary, which zlib reports differently from bad data.
        var pdf = TestPdf.SinglePage();
        pdf.AddStream(5, "/Filter /FlateDecode", data);
        pdf.AddStream(6, "/Type /ObjStm /N 1 /First 4 /Filter /FlateDecode", data);
        pdf.Compressed(7, stream: 6, index: 0);
        pdf.FinishStream(8);
        var document = TestPdf.Open(pdf.ToArray());

        Assert.False(document.TryDecodeStream((CosStream)document.GetObject(new CosIndirectReference(5)), out _, out var error));
        Assert.Contains("FlateDecode", error, StringComparison.Ordinal);
        Assert.Same(CosNull.Instance, document.GetObject(new CosIndirectReference(7)));
    }

    [Fact]
    [Spec("COS-003/R4")]
    public void ObjectStreams_ShareOneDecompressionBudget()
    {
        var pdf = new TestPdf("1.5");
        var padding = new string(' ', 4000);
        pdf.AddObjectStream(5, [(1, "<< /Type /Catalog /Pages 2 0 R >>" + padding)]);
        pdf.AddObjectStream(6, [(2, "<< /Type /Pages /Kids [] >>" + padding)]);
        pdf.FinishStream(7);
        var bytes = pdf.ToArray();

        Assert.True(CosReader.TryOpen(bytes, 9000, out _, out var error), error);
        Assert.False(CosReader.TryOpen(bytes, 7000, out _, out error));
        Assert.Contains("decompress", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [Spec("COS-003/R4")]
    [InlineData("/W [0 0 0] /Index [0 999999999]")]
    [InlineData("/W [1 4 2] /Index [0 999999999]")]
    [InlineData("/W [1 9 2]")]
    [InlineData("/W [1 4]")]
    [InlineData("/W [1 4 2] /Index [-1 1]")]
    [InlineData("/W [1 4 2] /Index [0]")]
    public void InvalidCrossReferenceStreams_AreAnError(string entries)
    {
        var pdf = TestPdf.SinglePage();
        var start = pdf.Position;
        pdf.AddStream(5, $"/Type /XRef /Size 6 /Root 1 0 R {entries}", new byte[14]);
        pdf.End(start);

        Assert.Contains("cross-reference", TestPdf.OpenError(pdf.ToArray()), StringComparison.Ordinal);
    }

    [Theory]
    [Spec("COS-003/R4")]
    [InlineData("0 999999999")]
    [InlineData("999999999 1\n0000000000 00000 n")]
    [InlineData("0 3000000")]
    public void ImpossibleClassicSubsections_AreAnError(string subsection)
    {
        var pdf = TestPdf.SinglePage();
        var start = pdf.Position;
        pdf.Append($"xref\n{subsection}\ntrailer\n<< /Root 1 0 R >>\n");
        pdf.End(start);

        TestPdf.OpenError(pdf.ToArray());
    }

    [Fact]
    [Spec("COS-003/R4")]
    public Task ContentArraysSharedByManyPages_AreBounded() => Run(static () =>
    {
        const int Pages = 3000;
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, $"<< /Type /Pages /Kids [{string.Join(' ', Enumerable.Range(10, Pages).Select(static n => $"{n} 0 R"))}] >>");
        pdf.Add(3, $"[{string.Join(' ', Enumerable.Repeat("4 0 R", 2000))}]");
        pdf.AddStream(4, string.Empty, "q Q"u8);
        foreach (var number in Enumerable.Range(10, Pages))
        {
            pdf.Add(number, "<< /Type /Page /Contents 3 0 R >>");
        }

        pdf.FinishTable();

        Assert.Contains("content streams", TestPdf.OpenError(pdf.ToArray()), StringComparison.Ordinal);
    });

    [Fact]
    [Spec("COS-003/R4")]
    public Task ObjectsNestedInsideEachOther_AreBounded() => Run(static () =>
    {
        // Each page object holds all later ones inside a string: parsing them all is quadratic.
        const int Pages = 20_000;
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, $"<< /Type /Pages /Kids [{string.Join(' ', Enumerable.Range(3, Pages).Select(static n => $"{n} 0 R"))}] >>");
        foreach (var number in Enumerable.Range(3, Pages))
        {
            pdf.Restore(number, pdf.Position);
            pdf.Append($"{number} 0 obj<</Type/Page/X(");
        }

        pdf.Append(string.Concat(Enumerable.Repeat(")>>endobj ", Pages)));
        pdf.FinishTable();

        Assert.Contains("overlap", TestPdf.OpenError(pdf.ToArray()), StringComparison.Ordinal);
    });

    [Fact]
    [Spec("COS-003/R4")]
    public void ObjectStreamOffsetsThatDoNotIncrease_AreRejected()
    {
        var pdf = TestPdf.SinglePage();
        var data = "7 0 8 0 (same)"u8.ToArray();
        pdf.AddStream(5, "/Type /ObjStm /N 2 /First 8", data);
        pdf.Compressed(7, stream: 5, index: 0);
        pdf.FinishStream(6);

        Assert.Same(CosNull.Instance, TestPdf.Open(pdf.ToArray()).GetObject(new CosIndirectReference(7)));
    }

    // Small files that use every structure the reader knows.
    private static IEnumerable<byte[]> Seeds()
    {
        yield return SamplePdf.Create().Bytes.ToArray();

        var updated = TestPdf.SinglePage();
        updated.Add(5, "<< /Length 6 0 R >> stream\nabc\nendstream");
        updated.Add(6, "3");
        updated.FinishTable();
        updated.Add(3, "<< /Type /Page /Parent 2 0 R /Contents [4 0 R 5 0 R] /Rotate 90 >>");
        updated.FinishTable();
        yield return updated.ToArray();

        // Uncompressed too, so that mutations reach the object stream and the cross-reference entries themselves.
        foreach (var compress in new[] { true, false })
        {
            var streams = new TestPdf("1.5");
            streams.AddObjectStream(
                5,
                [
                    (1, "<< /Type /Catalog /Pages 2 0 R >>"),
                    (2, "<< /Type /Pages /Kids [3 0 R] /MediaBox [0 0 9 9] >>"),
                    (3, "<< /Type /Page /Contents 4 0 R /Resources 8 0 R >>"),
                ],
                compress: compress);
            streams.AddObjectStream(7, [(8, "<< /N (x) >>")], "/Extends 5 0 R", compress);
            streams.AddStream(4, "/Filter /FlateDecode", TestPdf.Deflate("q Q"u8));
            streams.FinishStream(6, predictor: compress ? 12 : 1, compress: compress);
            yield return streams.ToArray();
        }

        var hybrid = TestPdf.SinglePage();
        hybrid.AddObjectStream(5, [(6, "(hidden)")]);
        var stream = hybrid.AddCrossReferenceStream(7, string.Empty);
        hybrid.Free(6);
        hybrid.FinishTable($"/Root 1 0 R /XRefStm {stream}");
        yield return hybrid.ToArray();
    }

    // Opens and then touches everything a caller could.
    private static void Exercise(byte[] bytes)
    {
        if (!CosReader.TryOpen(bytes, out var document, out var error))
        {
            Assert.NotEmpty(error);
            return;
        }

        for (var number = 1; number <= 30; number++)
        {
            var value = document.Resolve(new CosIndirectReference(number));
            if (value is CosStream stream)
            {
                document.TryDecodeStream(stream, out _, out _);
            }
        }

        foreach (var page in document.Pages)
        {
            foreach (var content in page.Contents)
            {
                document.TryDecodeStream(content, out _, out _);
            }
        }
    }

    // A hang fails the test instead of blocking the run.
    private static Task Run(Action action) => Task.Run(action).WaitAsync(Patience);
}
