using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed partial class CosFlateTests
{
    [Fact]
    [Spec("COS-001/R4")]
    public void FlateStream_InflatesBackAndDeclaresExactLength()
    {
        var data = Enumerable.Range(0, 4096).Select(static i => (byte)(i % 7)).ToArray();

        var (dictionary, body) = WriteStream(new CosStream(data, CosStreamCompression.Flate));

        Assert.Equal($"<< /Filter /FlateDecode /Length {body.Length} >>", dictionary);
        Assert.True(body.Length < data.Length);
        using var inflated = new MemoryStream();
        using (var zlib = new ZLibStream(new MemoryStream(body), CompressionMode.Decompress))
        {
            zlib.CopyTo(inflated);
        }

        Assert.Equal(data, inflated.ToArray());
    }

    // Ported from typst/pdf-writer src/object.rs `test_streams`.
    [Fact]
    [Spec("COS-001/R4")]
    public void RawStream_IsWrittenVerbatimWithItsLength()
    {
        var stream = new CosStream("Hi there!"u8.ToArray());
        stream.Dictionary["Filter"] = new CosName("Crypt");

        var (dictionary, body) = WriteStream(stream);

        Assert.Equal("<< /Filter /Crypt /Length 9 >>", dictionary);
        Assert.Equal("Hi there!"u8.ToArray(), body);
    }

    [Fact]
    [Spec("COS-001/R4")]
    public void Length_ReplacesACallerSuppliedValueWithoutMutatingTheModel()
    {
        var stream = new CosStream("abc"u8.ToArray(), CosStreamCompression.Flate);
        stream.Dictionary["Length"] = new CosInteger(999);

        var (dictionary, body) = WriteStream(stream);

        Assert.Equal($"<< /Filter /FlateDecode /Length {body.Length} >>", dictionary);
        Assert.Equal(999, ((CosInteger)stream.Dictionary["Length"]).Value);
        Assert.False(stream.Dictionary.ContainsKey("Filter"));
    }

    [Fact]
    [Spec("COS-001/R4")]
    public void EmptyStream_IsValid()
    {
        var (dictionary, body) = WriteStream(new CosStream(ReadOnlyMemory<byte>.Empty));

        Assert.Equal("<< /Length 0 >>", dictionary);
        Assert.Empty(body);
    }

    [Fact]
    [Spec("COS-001/R4")]
    public void EmptyFlateStream_IsStillAZlibStream()
    {
        var (dictionary, body) = WriteStream(new CosStream(ReadOnlyMemory<byte>.Empty, CosStreamCompression.Flate));

        Assert.Equal("<< /Filter /FlateDecode /Length 8 >>", dictionary);
        // Header 78 9C, an empty final block, Adler-32 = 1. ZLibStream also reads zero bytes without complaint.
        Assert.Equal([0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01], body);
        using var inflated = new MemoryStream();
        using (var zlib = new ZLibStream(new MemoryStream(body), CompressionMode.Decompress))
        {
            zlib.CopyTo(inflated);
        }

        Assert.Empty(inflated.ToArray());
    }

    [Fact]
    [Spec("COS-001/R4")]
    public void Flate_RejectsDataThatAlreadyHasAFilter()
    {
        var stream = new CosStream("abc"u8.ToArray(), CosStreamCompression.Flate);
        stream.Dictionary["Filter"] = new CosName("DCTDecode");

        Assert.Throws<InvalidOperationException>(() => WriteStream(stream));
    }

    private static (string Dictionary, byte[] Body) WriteStream(CosStream stream)
    {
        var text = CosText.Serialize(stream);
        var match = StreamObject().Match(text);
        Assert.True(match.Success, text);
        var body = CosText.Bytes(match.Groups["body"].Value);
        var length = Regex.Match(match.Groups["dictionary"].Value, @"/Length (\d+)").Groups[1].Value;
        Assert.Equal(body.Length, int.Parse(length, CultureInfo.InvariantCulture));
        return (match.Groups["dictionary"].Value, body);
    }

    [GeneratedRegex(@"^(?<dictionary><<.*>>)\nstream\n(?<body>.*)\nendstream$", RegexOptions.Singleline)]
    private static partial Regex StreamObject();
}
