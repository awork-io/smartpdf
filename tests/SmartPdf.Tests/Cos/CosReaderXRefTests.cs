using System.Text;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class CosReaderXRefTests
{
    [Fact]
    [Spec("COS-003/R2")]
    public void ClassicTable_WithSubsectionsAndFreeEntries_ResolvesObjects()
    {
        var pdf = TestPdf.SinglePage();
        pdf.Add(10, "(ten)");
        pdf.Add(11, "11", generation: 3);
        pdf.Free(7);
        pdf.FinishTable();

        var document = TestPdf.Open(pdf.ToArray());

        Assert.Equal("ten", Text(document.GetObject(new CosIndirectReference(10))));
        Assert.Equal(11, Integer(document.GetObject(new CosIndirectReference(11, 3))));
        Assert.Same(CosNull.Instance, document.GetObject(new CosIndirectReference(11)));
        Assert.Same(CosNull.Instance, document.GetObject(new CosIndirectReference(7)));
        Assert.Same(CosNull.Instance, document.GetObject(new CosIndirectReference(500)));
    }

    [Fact]
    [Spec("COS-003/R2")]
    public void PrevChain_TheNewestEntryWins()
    {
        var pdf = TestPdf.SinglePage();
        pdf.Add(5, "(first)");
        pdf.Add(6, "(removed later)");
        pdf.FinishTable("/Root 1 0 R /Info 5 0 R");
        pdf.Add(5, "(second)");
        pdf.Free(6);
        pdf.FinishTable("/Root 1 0 R /Info 5 0 R");
        pdf.Add(7, "(third)");
        pdf.FinishTable();

        var document = TestPdf.Open(pdf.ToArray());

        Assert.Equal("second", Text(document.GetObject(new CosIndirectReference(5))));
        Assert.Same(CosNull.Instance, document.GetObject(new CosIndirectReference(6)));
        Assert.Equal("third", Text(document.GetObject(new CosIndirectReference(7))));
        Assert.Single(document.Pages);
        Assert.True(document.Trailer.ContainsKey("Prev"));
    }

    [Fact]
    [Spec("COS-003/R2")]
    public void WriterIncrementalUpdate_ResolvesTheLatestRevision()
    {
        var original = SamplePdf.Create();
        var writer = CosWriter.CreateIncrementalUpdate(original);
        var stale = TestPdf.Open(original.Bytes.ToArray()).Pages[0];
        var changed = new CosDictionary();
        foreach (var (key, value) in stale.Dictionary)
        {
            changed[key] = value;
        }

        changed["Rotate"] = new CosInteger(90);
        writer.WriteObject(stale.Reference, changed);

        var document = TestPdf.Open(writer.Finish().Bytes.ToArray());

        Assert.Equal(90, Assert.Single(document.Pages).Rotate);
    }

    [Theory]
    [Spec("COS-003/R2")]
    [InlineData(1)]
    [InlineData(12)]
    public void CrossReferenceStream_WithObjectStream_Opens(int predictor)
    {
        var pdf = new TestPdf("1.5");
        pdf.AddObjectStream(5, [
            (1, "<< /Type /Catalog /Pages 2 0 R >>"),
            (2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 100] >>"),
            (3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Note 8 0 R >>"),
            (8, "(compressed)"),
        ]);
        pdf.AddStream(4, string.Empty, "q Q"u8);
        pdf.Free(7);
        pdf.FinishStream(6, predictor: predictor);

        var document = TestPdf.Open(pdf.ToArray());

        var page = Assert.Single(document.Pages);
        Assert.Equal(new CosRectangle(0, 0, 200, 100), page.MediaBox);
        Assert.Equal("compressed", Text(document.Resolve(page.Dictionary["Note"])));
        Assert.Equal("q Q"u8.ToArray(), Assert.Single(page.Contents).Data.ToArray());
        Assert.Same(CosNull.Instance, document.GetObject(new CosIndirectReference(7)));
        Assert.Equal(new CosIndirectReference(1), document.Trailer["Root"]);
        Assert.False(document.Trailer.ContainsKey("Filter"));
        Assert.False(document.Trailer.ContainsKey("W"));
    }

    [Fact]
    [Spec("COS-003/R2")]
    public void CrossReferenceStreamRevisions_AreChainedThroughPrev()
    {
        var pdf = new TestPdf("1.5");
        pdf.AddObjectStream(5, [
            (1, "<< /Type /Catalog /Pages 2 0 R >>"),
            (2, "<< /Type /Pages /Kids [] >>"),
            (3, "(old)"),
        ]);
        pdf.FinishStream(6);
        pdf.Add(3, "(new)");
        pdf.FinishStream(7);

        var document = TestPdf.Open(pdf.ToArray());

        Assert.Equal("new", Text(document.GetObject(new CosIndirectReference(3))));
        Assert.Empty(document.Pages);
    }

    [Fact]
    [Spec("COS-003/R2")]
    public void CrossReferenceStream_WithoutTypeFieldAndIndex_ReadsUncompressedEntries()
    {
        var pdf = new TestPdf("1.5");
        var offsets = new List<int> { 0 };
        foreach (var body in new[] { "<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [] >>" })
        {
            offsets.Add(pdf.Position);
            pdf.Append($"{offsets.Count - 1} 0 obj {body} endobj\n");
        }

        var start = pdf.Position;
        offsets.Add(start);

        // /W [0 2 0]: every entry is type 1, generation 0. No /Index: 0 to /Size - 1.
        var rows = offsets.SelectMany(static o => new[] { (byte)(o >> 8), (byte)o }).ToArray();
        pdf.Append($"3 0 obj << /Type /XRef /Size 4 /W [0 2 0] /Root 1 0 R /Length {rows.Length} >> stream\n");
        pdf.Append(Encoding.Latin1.GetString(rows));
        pdf.Append("\nendstream endobj\n");
        pdf.End(start);

        Assert.Empty(TestPdf.Open(pdf.ToArray()).Pages);
    }

    [Fact]
    [Spec("COS-003/R2")]
    public void HybridFile_ReadsHiddenObjectsFromXRefStm()
    {
        var pdf = TestPdf.SinglePage();
        pdf.AddObjectStream(5, [(6, "(hidden)")]);

        // The classic table lists object 6 as free, so that older readers ignore it.
        var hidden = pdf.AddCrossReferenceStream(7, string.Empty);
        foreach (var number in new[] { 0, 6 })
        {
            pdf.Free(number, 65535);
        }

        var whole = Encoding.Latin1.GetString(pdf.ToArray());
        foreach (var number in new[] { 1, 2, 3, 4, 5, 7 })
        {
            pdf.Restore(number, whole.IndexOf($"\n{number} 0 obj", StringComparison.Ordinal) + 1);
        }

        pdf.FinishTable($"/Root 1 0 R /XRefStm {hidden}");

        var document = TestPdf.Open(pdf.ToArray());

        Assert.Equal("hidden", Text(document.GetObject(new CosIndirectReference(6))));
        Assert.Single(document.Pages);
    }

    [Fact]
    [Spec("COS-003/R2")]
    public void ObjectStreamThatExtendsAnother_IsReadAlongTheChain()
    {
        var pdf = TestPdf.SinglePage();
        pdf.AddObjectStream(5, [(8, "(eight)")]);
        pdf.AddObjectStream(6, [(9, "(nine)")], "/Extends 5 0 R");

        // The cross-reference puts object 8 in stream 6, which holds it only through /Extends.
        pdf.Compressed(8, stream: 6, index: 0);
        pdf.FinishStream(7);

        var document = TestPdf.Open(pdf.ToArray());

        Assert.Equal("eight", Text(document.GetObject(new CosIndirectReference(8))));
        Assert.Equal("nine", Text(document.GetObject(new CosIndirectReference(9))));
    }

    [Theory]
    [Spec("COS-003/R2")]
    [InlineData(2, 1, 8, 6)]
    [InlineData(2, 3, 8, 4)]
    [InlineData(2, 1, 16, 4)]
    [InlineData(10, 3, 8, 4)]
    [InlineData(12, 3, 8, 4)]
    [InlineData(14, 1, 16, 4)]
    [InlineData(15, 4, 8, 3)]
    [InlineData(15, 1, 4, 5)]
    public void Predictors_AreUndone(int predictor, int colors, int bitsPerComponent, int columns)
    {
        var rowLength = ((colors * bitsPerComponent * columns) + 7) / 8;
        var bytesPerPixel = Math.Max(1, colors * bitsPerComponent / 8);
        var data = Enumerable.Range(0, rowLength * 10).Select(static i => (byte)((i * 97) ^ (i >> 3))).ToArray();
        byte[] encoded;
        if (predictor == 2)
        {
            encoded = [.. data];
            var size = bitsPerComponent / 8;
            for (var row = 0; row < data.Length; row += rowLength)
            {
                for (var i = rowLength - size; i >= colors * size; i -= size)
                {
                    if (size == 1)
                    {
                        encoded[row + i] = (byte)(data[row + i] - data[row + i - colors]);
                    }
                    else
                    {
                        var current = (data[row + i] << 8) | data[row + i + 1];
                        var left = (data[row + i - (2 * colors)] << 8) | data[row + i - (2 * colors) + 1];
                        encoded[row + i] = (byte)((current - left) >> 8);
                        encoded[row + i + 1] = (byte)(current - left);
                    }
                }
            }
        }
        else
        {
            encoded = TestPdf.PngEncode(data, rowLength, bytesPerPixel, static row => row % 5);
        }

        var pdf = TestPdf.SinglePage();
        pdf.AddStream(
            5,
            $"/Filter /FlateDecode /DecodeParms << /Predictor {predictor} /Colors {colors} /BitsPerComponent {bitsPerComponent} /Columns {columns} >>",
            TestPdf.Deflate(encoded));
        pdf.FinishTable();
        var document = TestPdf.Open(pdf.ToArray());

        var stream = Assert.IsType<CosStream>(document.GetObject(new CosIndirectReference(5)));

        Assert.True(document.TryDecodeStream(stream, out var decoded, out var error), error);
        Assert.Equal(data, decoded.ToArray());
    }

    [Fact]
    [Spec("COS-003/R2")]
    public void FilterArraysAndUnfilteredStreams_AreDecoded()
    {
        var pdf = TestPdf.SinglePage("BT ET");
        pdf.AddStream(5, "/Filter [/FlateDecode /FlateDecode] /DecodeParms [null 9 0 R]", TestPdf.Deflate(TestPdf.Deflate("twice"u8)));
        pdf.FinishTable();
        var document = TestPdf.Open(pdf.ToArray());

        Assert.True(document.TryDecodeStream((CosStream)document.GetObject(new CosIndirectReference(5)), out var twice, out _));
        Assert.True(document.TryDecodeStream(document.Pages[0].Contents[0], out var plain, out _));

        Assert.Equal("twice"u8.ToArray(), twice.ToArray());
        Assert.Equal("BT ET"u8.ToArray(), plain.ToArray());
    }

    [Theory]
    [Spec("COS-003/R2")]
    [InlineData("/Filter /DCTDecode", "DCTDecode")]
    [InlineData("/Filter [/FlateDecode /ASCII85Decode]", "ASCII85Decode")]
    [InlineData("/Filter /FlateDecode /DecodeParms << /Predictor 7 >>", "predictor")]
    [InlineData("/Filter /FlateDecode /DecodeParms << /Predictor 12 /Columns 100 >>", "predictor")]
    [InlineData("/Filter /FlateDecode /DecodeParms << /Predictor 2 /BitsPerComponent 4 >>", "predictor")]
    [InlineData("/Filter 12", "Filter")]
    public void UnsupportedEncodings_AreReported(string entries, string expected)
    {
        var pdf = TestPdf.SinglePage();
        pdf.AddStream(5, entries, TestPdf.Deflate("abc"u8));
        pdf.FinishTable();
        var document = TestPdf.Open(pdf.ToArray());

        Assert.False(document.TryDecodeStream((CosStream)document.GetObject(new CosIndirectReference(5)), out _, out var error));
        Assert.Contains(expected, error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Spec("COS-003/R2")]
    public void BytesBeforeTheHeader_ShiftAllOffsets()
    {
        var pdf = new TestPdf(prefix: "junk before the header\n");
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [] >>");
        pdf.FinishTable();

        Assert.Empty(TestPdf.Open(pdf.ToArray()).Pages);
    }

    private static string Text(CosObject value) => Encoding.Latin1.GetString(Assert.IsType<CosString>(value).Bytes.Span);

    private static long Integer(CosObject value) => Assert.IsType<CosInteger>(value).Value;
}
