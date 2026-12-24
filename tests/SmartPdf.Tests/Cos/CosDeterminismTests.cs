using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class CosDeterminismTests
{
    [Theory]
    [Spec("COS-001/R5")]
    [InlineData(PdfVersion.Pdf17)]
    [InlineData(PdfVersion.Pdf20)]
    public void SameObjectGraph_YieldsIdenticalBytes(PdfVersion version)
    {
        var first = SamplePdf.Create(version).Bytes.ToArray();
        var second = SamplePdf.Create(version).Bytes.ToArray();

        Assert.Equal(first, second);
    }

    [Fact]
    [Spec("COS-001/R5")]
    public void GeneratedFileId_FollowsContent()
    {
        var plain = SamplePdf.Create();
        var changed = SamplePdf.Create(extendCatalog: static (_, catalog) => catalog["Lang"] = new CosString("de"u8.ToArray()));

        Assert.NotEqual(FileId(plain), FileId(changed));
        Assert.Equal(FileId(plain), FileId(SamplePdf.Create()));
    }

    [Fact]
    [Spec("COS-001/R5")]
    public void CallerSuppliedFileId_IsKept()
    {
        var writer = new CosWriter();
        var root = writer.WriteObject(CosText.Catalog());
        var id = new CosString("0123456789abcdef"u8.ToArray(), CosStringFormat.Hex);

        var revision = writer.Finish(new CosDictionary { ["Root"] = root, ["ID"] = new CosArray { id, id } });

        Assert.Equal("[<30313233343536373839616263646566> <30313233343536373839616263646566>]", FileId(revision));
    }

    private static string FileId(CosRevision revision)
    {
        var text = CosText.Latin1(revision.Bytes);
        var start = text.LastIndexOf("/ID ", StringComparison.Ordinal) + 4;
        return text[start..(text.IndexOf(']', start) + 1)];
    }
}
