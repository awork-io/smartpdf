using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using UglyToad.PdfPig;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed partial class CosExtensionSeamTests
{
    [Fact]
    [Spec("COS-001/R6")]
    public void Placeholder_ReservesAFixedWidthAndIsPatchedAfterFinish()
    {
        var byteRange = new CosPlaceholder(40);
        var writer = new CosWriter();
        var root = writer.WriteObject(new CosDictionary { ["ByteRange"] = byteRange });
        var revision = writer.Finish(new CosDictionary { ["Root"] = root });
        var before = revision.Bytes.ToArray();
        var range = writer.GetPlaceholderRange(byteRange);

        Assert.Equal(40, range.GetOffsetAndLength(before.Length).Length);
        Assert.Equal("null".PadRight(40), CosText.Latin1(before.AsMemory()[range]));

        writer.Patch(byteRange, new CosArray { new CosInteger(0), new CosInteger(before.Length) });

        Assert.Equal(before.Length, revision.Bytes.Length);
        Assert.Equal($"[0 {before.Length}]".PadRight(40), CosText.Latin1(revision.Bytes[range]));
    }

    [Fact]
    [Spec("COS-001/R6")]
    public void HexPlaceholder_PadsZerosInsideTheString()
    {
        var contents = CosPlaceholder.HexString(8);
        var writer = new CosWriter();
        var root = writer.WriteObject(new CosDictionary { ["Contents"] = contents });
        var revision = writer.Finish(new CosDictionary { ["Root"] = root });
        var range = writer.GetPlaceholderRange(contents);

        Assert.Equal("<0000000000000000>", CosText.Latin1(revision.Bytes[range]));

        writer.Patch(contents, new CosString(new byte[] { 0xAB, 0xCD }));

        Assert.Equal("<ABCD000000000000>", CosText.Latin1(revision.Bytes[range]));
    }

    [Fact]
    [Spec("COS-001/R6")]
    public void Placeholder_RejectsOverflowReuseAndUnknownInstances()
    {
        var placeholder = new CosPlaceholder(4);
        var writer = new CosWriter();
        writer.WriteObject(placeholder);

        Assert.Throws<ArgumentException>(() => writer.Patch(placeholder, new CosInteger(12345)));
        Assert.Throws<InvalidOperationException>(() => writer.WriteObject(placeholder));
        Assert.Throws<ArgumentException>(() => writer.GetPlaceholderRange(new CosPlaceholder(4)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosPlaceholder(3));
    }

    [Fact]
    [Spec("COS-001/R6")]
    public void Transform_AppliesPerObjectToStringsAndEncodedStreamData()
    {
        var transform = new RecordingTransform();
        var writer = new CosWriter(transform: transform);
        var root = writer.WriteObject(new CosDictionary { ["A"] = new CosArray { new CosString("abc"u8.ToArray()) } });
        var stream = new CosStream("data"u8.ToArray(), CosStreamCompression.Flate);
        stream.Dictionary["S"] = new CosString("s"u8.ToArray());
        var streamReference = writer.WriteObject(stream);
        var placeholder = CosPlaceholder.HexString(2);
        writer.WriteObject(new CosDictionary { ["Contents"] = placeholder });

        var text = CosText.Latin1(writer.Finish(new CosDictionary
        {
            ["Root"] = root,
            ["Probe"] = new CosString("clear"u8.ToArray()),
        }).Bytes);

        Assert.Equal([(root, "abc"), (streamReference, "s")], transform.Strings);
        var (owner, encoded) = Assert.Single(transform.Streams);
        Assert.Equal(streamReference, owner);
        Assert.Equal(0x78, encoded[0]); // zlib header: the transform sees compressed bytes.
        Assert.Contains("(cba)", text, StringComparison.Ordinal);
        Assert.Contains($"/Length {encoded.Length + 1} >>", text, StringComparison.Ordinal);
        Assert.Contains("/Contents <0000>", text, StringComparison.Ordinal);
        Assert.Contains("(clear)", text, StringComparison.Ordinal); // trailer is never transformed
    }

    [Theory]
    [Spec("COS-001/R6")]
    [InlineData(PdfVersion.Pdf17)]
    [InlineData(PdfVersion.Pdf20)]
    public void IncrementalUpdate_AppendsWithoutTouchingOriginalBytes(PdfVersion version)
    {
        var original = SamplePdf.Create(version);
        var writer = CosWriter.CreateIncrementalUpdate(original);
        writer.WriteObject(new CosIndirectReference(1), new CosDictionary
        {
            ["Type"] = new CosName("Catalog"),
            ["Pages"] = new CosIndirectReference(2),
            ["Lang"] = new CosString("de"u8.ToArray()),
        });
        var added = writer.WriteObject(CosBoolean.True);

        var updated = writer.Finish();

        Assert.Equal(5, added.ObjectNumber);
        Assert.Equal(original.Bytes.ToArray(), updated.Bytes[..original.Bytes.Length].ToArray());
        var text = CosText.Latin1(updated.Bytes);
        var appended = text[original.Bytes.Length..];
        var previousXRef = StartXRef().Match(CosText.Latin1(original.Bytes)).Groups[1].Value;
        var xref = int.Parse(StartXRef().Match(text).Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.Matches("^xref\n1 1\n\\d{10} 00000 n\r\n5 1\n\\d{10} 00000 n\r\ntrailer\n", text[xref..]);
        Assert.Contains($"/Size 6 /Prev {previousXRef} >>", appended, StringComparison.Ordinal);
        Assert.Contains("/Root 1 0 R", appended, StringComparison.Ordinal);

        var originalIds = Ids().Match(CosText.Latin1(original.Bytes));
        var updatedIds = Ids().Match(appended);
        Assert.Equal(originalIds.Groups[1].Value, updatedIds.Groups[1].Value);
        Assert.NotEqual(originalIds.Groups[2].Value, updatedIds.Groups[2].Value);

        using var document = PdfDocument.Open(updated.Bytes.ToArray(), SamplePdf.Parsing(version));
        Assert.Equal(1, document.NumberOfPages);
        Assert.True(document.Structure.Catalog.CatalogDictionary.Data.ContainsKey("Lang"));
    }

    [Fact]
    [Spec("COS-001/R6")]
    public void IncrementalUpdate_KeepsOneXRefEntryPerObjectNumber()
    {
        var first = new CosWriter();
        first.WriteObject(new CosIndirectReference(1), CosText.Catalog());
        first.WriteObject(new CosIndirectReference(3), CosNull.Instance);
        var original = first.Finish(new CosDictionary { ["Root"] = new CosIndirectReference(1) });

        // Fill the old gap (2) and leave a new one (4).
        var writer = CosWriter.CreateIncrementalUpdate(original);
        writer.WriteObject(new CosIndirectReference(2), CosNull.Instance);
        writer.WriteObject(new CosIndirectReference(5), CosNull.Instance);
        var text = CosText.Latin1(writer.Finish().Bytes)[original.Bytes.Length..];

        Assert.Matches(
            "xref\n0 1\n0000000004 65535 f\r\n2 1\n\\d{10} 00000 n\r\n4 2\n0000000000 00000 f\r\n\\d{10} 00000 n\r\ntrailer\n",
            text);
    }

    private sealed class RecordingTransform : ICosObjectTransform
    {
        public List<(CosIndirectReference Owner, string Value)> Strings { get; } = [];

        public List<(CosIndirectReference Owner, byte[] Data)> Streams { get; } = [];

        public ReadOnlyMemory<byte> TransformString(CosIndirectReference owner, ReadOnlyMemory<byte> value)
        {
            Strings.Add((owner, CosText.Latin1(value)));
            var reversed = value.ToArray();
            Array.Reverse(reversed);
            return reversed;
        }

        public ReadOnlyMemory<byte> TransformStreamData(
            CosIndirectReference owner,
            CosDictionary dictionary,
            ReadOnlyMemory<byte> encodedData)
        {
            Streams.Add((owner, encodedData.ToArray()));
            return (byte[])[.. encodedData.Span, 0];
        }
    }

    [GeneratedRegex(@"startxref\n(\d+)\n%%EOF\n$")]
    private static partial Regex StartXRef();

    [GeneratedRegex(@"/ID \[(<[0-9A-F]+>) (<[0-9A-F]+>)\]")]
    private static partial Regex Ids();
}
