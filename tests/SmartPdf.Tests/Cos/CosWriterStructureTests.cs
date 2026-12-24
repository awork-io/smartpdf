using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using UglyToad.PdfPig;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed partial class CosWriterStructureTests
{
    [Theory]
    [Spec("COS-001/R2")]
    [InlineData(PdfVersion.Pdf17, "%PDF-1.7\n")]
    [InlineData(PdfVersion.Pdf20, "%PDF-2.0\n")]
    public void Header_HasVersionAndBinaryMarker(PdfVersion version, string header)
    {
        var text = CosText.Latin1(SamplePdf.Create(version).Bytes);

        Assert.StartsWith(header + "%\u00E2\u00E3\u00CF\u00D3\n", text, StringComparison.Ordinal);
        Assert.EndsWith("\n%%EOF\n", text, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("COS-001/R2")]
    public void Writer_RejectsUnknownVersion() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosWriter((PdfVersion)99));

    [Theory]
    [Spec("COS-001/R2")]
    [InlineData(PdfVersion.Pdf17)]
    [InlineData(PdfVersion.Pdf20)]
    public void XRefOffsets_PointAtTheirObjects(PdfVersion version)
    {
        var text = CosText.Latin1(SamplePdf.Create(version).Bytes);

        var startXRef = int.Parse(StartXRef().Match(text).Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.StartsWith("xref\n0 5\n0000000000 65535 f\r\n", text[startXRef..], StringComparison.Ordinal);

        var entries = InUseEntry().Matches(text[startXRef..]);
        Assert.Equal(4, entries.Count);
        for (var i = 0; i < entries.Count; i++)
        {
            var offset = int.Parse(entries[i].Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.StartsWith($"{i + 1} 0 obj\n", text[offset..], StringComparison.Ordinal);
        }

        Assert.Contains("trailer\n<< /Root 1 0 R /ID [<", text, StringComparison.Ordinal);
        Assert.Contains("/Size 5 >>\nstartxref\n", text, StringComparison.Ordinal);
    }

    // Ported from typst/pdf-writer src/lib.rs `test_xref_free_list_short`.
    [Fact]
    [Spec("COS-001/R2")]
    public void XRef_ListsConsecutiveObjects()
    {
        var writer = new CosWriter();
        writer.WriteObject(new CosIndirectReference(1), CosText.Catalog());
        writer.WriteObject(new CosIndirectReference(2), new CosInteger(2));

        var text = Write(writer);

        Assert.Contains("xref\n0 3\n0000000000 65535 f\r\n", text, StringComparison.Ordinal);
        Assert.Equal(2, InUseEntry().Count(text));
    }

    // Ported from typst/pdf-writer src/lib.rs `test_xref_free_list_long`.
    [Fact]
    [Spec("COS-001/R2")]
    public void XRef_LinksUnwrittenObjectNumbersIntoTheFreeList()
    {
        var writer = new CosWriter();
        writer.WriteObject(new CosIndirectReference(1), CosText.Catalog());
        writer.WriteObject(new CosIndirectReference(2), new CosInteger(2));
        writer.WriteObject(new CosIndirectReference(5), new CosInteger(5));

        var text = Write(writer);

        Assert.Matches(
            "xref\n0 6\n0000000003 65535 f\r\n\\d{10} 00000 n\r\n\\d{10} 00000 n\r\n"
            + "0000000004 00000 f\r\n0000000000 00000 f\r\n\\d{10} 00000 n\r\n",
            text);
    }

    // Ported from typst/pdf-writer src/lib.rs `test_xref_free_list_duplicate`.
    [Fact]
    [Spec("COS-001/R2")]
    public void Writer_RejectsAnObjectWrittenTwice()
    {
        var writer = new CosWriter();
        writer.WriteObject(new CosIndirectReference(3), new CosInteger(1));

        Assert.Throws<InvalidOperationException>(() => writer.WriteObject(new CosIndirectReference(3), new CosInteger(1)));
    }

    [Fact]
    [Spec("COS-001/R2")]
    public void Reserve_SkipsNumbersTheCallerAlreadyUsed()
    {
        var writer = new CosWriter();
        writer.WriteObject(new CosIndirectReference(4), CosNull.Instance);

        Assert.Equal(5, writer.Reserve().ObjectNumber);
    }

    [Fact]
    [Spec("COS-001/R2")]
    public void Finish_RequiresRootAndClosesTheWriter()
    {
        var writer = new CosWriter();
        var root = writer.WriteObject(CosText.Catalog());

        Assert.Throws<InvalidOperationException>(() => writer.Finish(new CosDictionary()));
        writer.Finish(new CosDictionary { ["Root"] = root });
        Assert.Throws<InvalidOperationException>(() => writer.WriteObject(CosNull.Instance));
        Assert.Throws<InvalidOperationException>(() => writer.Finish(new CosDictionary { ["Root"] = root }));
    }

    [Fact]
    [Spec("COS-001/R2")]
    public void Writer_IsUnusableAfterAHalfWrittenObject()
    {
        var writer = new CosWriter();
        var root = writer.WriteObject(CosText.Catalog());

        Assert.Throws<InvalidOperationException>(() => writer.WriteObject(new CosArray { new CosStream(ReadOnlyMemory<byte>.Empty) }));
        Assert.Throws<InvalidOperationException>(() => writer.Finish(new CosDictionary { ["Root"] = root }));
    }

    [Fact]
    [Spec("COS-001/R2")]
    public void Revision_CanBeCopiedToStreamsAndBufferWriters()
    {
        var revision = SamplePdf.Create();
        using var stream = new MemoryStream();
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();

        revision.WriteTo(stream);
        revision.WriteTo(buffer);

        Assert.Equal(revision.Bytes.ToArray(), stream.ToArray());
        Assert.Equal(revision.Bytes.ToArray(), buffer.WrittenMemory.ToArray());
    }

    [Theory]
    [Spec("COS-001/R2")]
    [InlineData(PdfVersion.Pdf17)]
    [InlineData(PdfVersion.Pdf20)]
    public void SampleDocument_ParsesWithPdfPig(PdfVersion version)
    {
        using var document = PdfDocument.Open(SamplePdf.Create(version).Bytes.ToArray(), SamplePdf.Parsing(version));

        Assert.Equal(1, document.NumberOfPages);
        var box = document.GetPage(1).MediaBox.Bounds;
        Assert.Equal(SamplePdf.PageWidth, box.Width, 3);
        Assert.Equal(SamplePdf.PageHeight, box.Height, 3);
        Assert.Equal(3, document.GetPage(1).Operations.Count);
    }

    private static string Write(CosWriter writer) =>
        CosText.Latin1(writer.Finish(new CosDictionary { ["Root"] = new CosIndirectReference(1) }).Bytes);

    [GeneratedRegex(@"startxref\n(\d+)\n%%EOF\n$")]
    private static partial Regex StartXRef();

    [GeneratedRegex(@"(\d{10}) \d{5} n\r\n")]
    private static partial Regex InUseEntry();
}
