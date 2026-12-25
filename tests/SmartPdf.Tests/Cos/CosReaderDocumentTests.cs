using System.Text;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class CosReaderDocumentTests
{
    [Theory]
    [Spec("COS-003/R3")]
    [InlineData(PdfVersion.Pdf17, "1.7")]
    [InlineData(PdfVersion.Pdf20, "2.0")]
    public void WriterOutput_Opens(PdfVersion version, string expected)
    {
        var document = TestPdf.Open(SamplePdf.Create(version).Bytes.ToArray());

        Assert.Equal(Version.Parse(expected), document.Version);
        Assert.Equal(new CosName("Catalog"), document.Root["Type"]);
        Assert.Equal(new CosIndirectReference(1), document.Trailer["Root"]);
        var page = Assert.Single(document.Pages);
        Assert.Equal(new CosIndirectReference(3), page.Reference);
        Assert.Equal(new CosName("Page"), page.Dictionary["Type"]);
        Assert.Equal(new CosRectangle(0, 0, SamplePdf.PageWidth, SamplePdf.PageHeight), page.MediaBox);
        Assert.Equal(page.MediaBox, page.CropBox);
        Assert.Equal(0, page.Rotate);
        Assert.Empty(page.Resources);
        Assert.True(document.TryDecodeStream(Assert.Single(page.Contents), out var content, out var error), error);
        Assert.Equal(SamplePdf.Content, Encoding.ASCII.GetString(content.Span));
    }

    [Theory]
    [Spec("COS-003/R3")]
    [InlineData("1.4", "/Version /1.6", "1.6")]
    [InlineData("1.7", "/Version /1.3", "1.7")]
    [InlineData("1.7", "/Version /2.0", "2.0")]
    [InlineData("1.7", "/Version /nonsense", "1.7")]
    public void CatalogVersion_OverridesAnEarlierHeader(string header, string catalog, string expected)
    {
        var pdf = new TestPdf(header);
        pdf.Add(1, $"<< /Type /Catalog /Pages 2 0 R {catalog} >>");
        pdf.Add(2, "<< /Type /Pages /Kids [] >>");
        pdf.FinishTable();

        Assert.Equal(Version.Parse(expected), TestPdf.Open(pdf.ToArray()).Version);
    }

    [Fact]
    [Spec("COS-003/R3")]
    public void PageTree_IsFlattenedInOrderWithInheritedAttributes()
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R 6 0 R 7 0 R] /Count 4 /MediaBox [0 0 10 20] /Rotate -90 /Resources 9 0 R >>");
        pdf.Add(3, "<< /Type /Pages /Parent 2 0 R /Kids [4 0 R 5 0 R] /MediaBox [30 40 0 0] /CropBox [1 1 9 9] >>");
        pdf.Add(4, "<< /Type /Page /Parent 3 0 R /Contents [10 0 R 11 0 R 99 0 R] >>");
        pdf.Add(5, "<< /Type /Page /Parent 3 0 R /MediaBox [0 0 12 0 R 13.5] /Rotate 450 /Resources << /ProcSet [/PDF] >> /Contents 14 0 R >>");
        pdf.Add(6, "<< /Type /Page /Parent 2 0 R >>");
        pdf.Add(7, "<< /Parent 2 0 R /Kids [8 0 R] >>");
        pdf.Add(8, "<< /Parent 7 0 R /Rotate 0 /CropBox [2 2 3 3] /Contents null >>");
        pdf.Add(9, "<< /Font << >> >>");
        pdf.AddStream(10, string.Empty, "q"u8);
        pdf.AddStream(11, string.Empty, "Q"u8);
        pdf.Add(12, "7");
        pdf.Add(14, "[10 0 R]");
        pdf.FinishTable();

        var pages = TestPdf.Open(pdf.ToArray()).Pages;

        Assert.Equal([4, 5, 6, 8], pages.Select(static p => p.Reference.ObjectNumber));
        Assert.Equal(new CosRectangle(0, 0, 30, 40), pages[0].MediaBox);
        Assert.Equal(new CosRectangle(1, 1, 9, 9), pages[0].CropBox);
        Assert.Equal(270, pages[0].Rotate);
        Assert.True(pages[0].Resources.ContainsKey("Font"));
        Assert.Equal(["q", "Q"], pages[0].Contents.Select(static s => Encoding.ASCII.GetString(s.Data.Span)));
        Assert.False(pages[0].Dictionary.ContainsKey("MediaBox"));

        Assert.Equal(new CosRectangle(0, 0, 7, 13.5), pages[1].MediaBox);
        Assert.Equal(7, pages[1].MediaBox!.Value.Width);
        Assert.Equal(13.5, pages[1].MediaBox!.Value.Height);
        Assert.Equal(90, pages[1].Rotate);
        Assert.True(pages[1].Resources.ContainsKey("ProcSet"));
        Assert.Single(pages[1].Contents);

        Assert.Equal(new CosRectangle(0, 0, 10, 20), pages[2].MediaBox);
        Assert.Equal(pages[2].MediaBox, pages[2].CropBox);
        Assert.Equal(270, pages[2].Rotate);
        Assert.Empty(pages[2].Contents);

        Assert.Equal(0, pages[3].Rotate);
        Assert.Equal(new CosRectangle(2, 2, 3, 3), pages[3].CropBox);
        Assert.Empty(pages[3].Contents);
    }

    [Theory]
    [Spec("COS-003/R3")]
    [InlineData("/Rotate 45")]
    [InlineData("/Rotate (90)")]
    [InlineData("/MediaBox [0 0 1]")]
    [InlineData("/MediaBox [0 0 1 (1)]")]
    public void InvalidPageAttributes_AreTreatedAsAbsent(string attributes)
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R] >>");
        pdf.Add(3, $"<< /Type /Page {attributes} >>");
        pdf.FinishTable();

        var page = Assert.Single(TestPdf.Open(pdf.ToArray()).Pages);

        Assert.Null(page.MediaBox);
        Assert.Null(page.CropBox);
        Assert.Equal(0, page.Rotate);
    }

    [Fact]
    [Spec("COS-003/R3")]
    public void References_AreFollowedAndUndefinedOnesAreNull()
    {
        var pdf = TestPdf.SinglePage();
        pdf.Add(5, "6 0 R");
        pdf.Add(6, "(end)");
        pdf.Add(7, "8 0 R");
        pdf.FinishTable();

        var document = TestPdf.Open(pdf.ToArray());

        Assert.IsType<CosString>(document.Resolve(new CosIndirectReference(5)));
        Assert.Equal(new CosIndirectReference(6), document.GetObject(new CosIndirectReference(5)));
        Assert.Same(CosNull.Instance, document.Resolve(new CosIndirectReference(7)));
        Assert.Same(CosBoolean.True, document.Resolve(CosBoolean.True));
        Assert.Same(CosNull.Instance, document.GetObject(new CosIndirectReference(4, 1)));
        Assert.Same(document.GetObject(new CosIndirectReference(4)), document.Pages[0].Contents[0]);
    }

    [Theory]
    [Spec("COS-003/R3")]
    [InlineData(true)]
    [InlineData(false)]
    public void EncryptedFiles_AreRejected(bool userPassword)
    {
        var encryption = new PdfEncryption { Seed = new byte[32], UserPassword = userPassword ? "secret" : string.Empty };
        var revision = SamplePdf.Create(PdfVersion.Pdf20, transform: new CosEncryptionTransform(encryption));

        Assert.Contains("ncrypted", TestPdf.OpenError(revision.Bytes.ToArray()), StringComparison.Ordinal);
    }

    [Theory]
    [Spec("COS-003/R3")]
    [InlineData("<< /Type /Catalog >>", "<< /Type /Pages /Kids [] >>", "/Root 1 0 R", "/Pages")]
    [InlineData("<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids 5 >>", "/Root 1 0 R", "/Kids")]
    [InlineData("<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [9 0 R] >>", "/Root 1 0 R", "page tree")]
    [InlineData("<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [<< /Type /Page >>] >>", "/Root 1 0 R", "page tree")]
    [InlineData("<< /Type /Catalog /Pages 2 0 R >>", "(not a dictionary)", "/Root 1 0 R", "/Pages")]
    [InlineData("<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] >>", "/Root 1 0 R", "/Contents")]
    [InlineData("<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [] >>", "", "/Root")]
    [InlineData("<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [] >>", "/Root 7 0 R", "/Root")]
    [InlineData("(catalog)", "<< /Type /Pages /Kids [] >>", "/Root 1 0 R", "/Root")]
    [InlineData("<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [] ", "/Root 1 0 R", "byte")]
    public void BrokenDocumentStructure_IsAnError(string catalog, string pages, string trailer, string expected)
    {
        var pdf = new TestPdf();
        pdf.Add(1, catalog);
        pdf.Add(2, pages);
        pdf.Add(3, "<< /Type /Page /Contents 4 0 R >>");
        pdf.Add(4, "(not a stream)");
        pdf.FinishTable(trailer);

        Assert.Contains(expected, TestPdf.OpenError(pdf.ToArray()), StringComparison.Ordinal);
    }

    [Theory]
    [Spec("COS-003/R2")]
    [Spec("COS-003/R3")]
    [InlineData("", "header")]
    [InlineData("hello", "header")]
    [InlineData("%PDF-x.y\nstartxref\n0\n%%EOF", "header")]
    [InlineData("%PDF-3.0\nstartxref\n0\n%%EOF", "header")]
    [InlineData("%PDF-1.7\n", "startxref")]
    [InlineData("%PDF-1.7\nstartxref\nx\n%%EOF", "byte")]
    [InlineData("%PDF-1.7\nstartxref\n99999999\n%%EOF", "cross-reference")]
    [InlineData("%PDF-1.7\nstartxref\n0\n%%EOF", "byte")]
    public void FilesThatAreNotPdf_AreAnError(string content, string expected) =>
        Assert.Contains(expected, TestPdf.OpenError(Encoding.ASCII.GetBytes(content)), StringComparison.Ordinal);
}
