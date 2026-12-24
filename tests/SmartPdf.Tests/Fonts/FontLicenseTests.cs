using System.Buffers.Binary;
using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.Fonts;

/// <summary>The <c>OS/2 fsType</c> embedding licence, which holds for every PDF and not only for PDF/A and PDF/UA.</summary>
public sealed class FontLicenseTests
{
    public static TheoryData<ushort, ConformanceProfile> ForbiddenRenders
    {
        get
        {
            var data = new TheoryData<ushort, ConformanceProfile>();
            foreach (ushort flags in new ushort[] { 0x0002, 0x0100, 0x0200, 0x0108 })
            {
                data.Add(flags, ConformanceProfile.None);
                data.Add(flags, ConformanceProfile.PdfA2b);
            }

            return data;
        }
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [InlineData(0x0000, false, false, false)]
    [InlineData(0x0002, true, false, false)]
    [InlineData(0x0004, false, false, false)]
    [InlineData(0x0006, false, false, false)] // The least restrictive permission wins.
    [InlineData(0x0100, false, true, false)]
    [InlineData(0x0200, false, false, true)]
    public void EmbeddingFlags_AreRead(ushort flags, bool restricted, bool noSubsetting, bool bitmapOnly)
    {
        var font = TestFonts.Parse(WithEmbeddingFlags(flags));

        Assert.Equal((restricted, noSubsetting, bitmapOnly), (font.IsRestrictedLicense, font.ForbidsSubsetting, font.IsBitmapOnly));
        Assert.Equal(!(restricted || noSubsetting || bitmapOnly), font.CanEmbedSubset);
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [MemberData(nameof(ForbiddenRenders))]
    public void ForbiddenEmbedding_ProducesNoPdf(ushort flags, ConformanceProfile profile)
    {
        var result = Render(flags, profile, new Paragraph("Hello"), new Paragraph("again"));

        var error = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-FNT-002", DiagnosticSeverity.Error), (error.Code, error.Severity));
        Assert.Equal("/sections/0/content/0/inlines/0", error.Path);
        Assert.True(result.Pdf.IsEmpty);
        Assert.Null(result.Revision);
        Assert.Throws<PdfRenderException>(() => result.WriteTo(new MemoryStream()));
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [InlineData(0x0002)]
    [InlineData(0x0100)]
    [InlineData(0x0200)]
    public void ForbiddenEmbedding_IsFoundForAnEmptyFormField(ushort flags)
    {
        var result = Render(flags, ConformanceProfile.None, new TextField("name"));

        Assert.Equal(("SPDF-FNT-002", "/sections/0/content/0"), Assert.Single(result.Problems()));
        Assert.True(result.Pdf.IsEmpty);
    }

    [Theory]
    [Spec("CNF-001/R5")]
    [InlineData(0x0000)]
    [InlineData(0x0004)]
    [InlineData(0x0008)]
    public void PermittedEmbedding_Renders(ushort flags)
    {
        var result = Render(flags, ConformanceProfile.PdfA2b, new Paragraph("Hello"));

        Assert.Empty(result.Diagnostics);
        Assert.False(result.Pdf.IsEmpty);
    }

    private static RenderResult Render(ushort flags, ConformanceProfile profile, params BlockNode[] content)
    {
        var document = new PdfDocument
        {
            Title = "Licence",
            Language = "en",
            Conformance = profile == ConformanceProfile.None ? [] : [profile],
            Sections = [new Section { Content = [.. content] }],
        };
        return SmartPdfRenderer.Render(document, new RenderOptions { DefaultFont = TestFonts.Parse(WithEmbeddingFlags(flags)) });
    }

    // Noto Sans with another OS/2 fsType.
    private static byte[] WithEmbeddingFlags(ushort flags)
    {
        var font = TestFonts.Bytes("NotoSans-Regular.ttf");
        var tables = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        for (var i = 0; i < tables; i++)
        {
            var record = font.AsSpan(12 + (16 * i), 16);
            if (Encoding.ASCII.GetString(record[..4]) == "OS/2")
            {
                var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
                BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(offset + 8), flags);
                return font;
            }
        }

        throw new InvalidOperationException("The fixture has no OS/2 table.");
    }
}
