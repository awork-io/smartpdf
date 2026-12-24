using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;
using UglyToad.PdfPig;
using Xunit;

namespace SmartPdf.Tests.Document;

public sealed class EmbeddedFileTests
{
    private static readonly byte[] Xml = Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><invoice>42</invoice>");

    private static readonly DocumentSettings Plain = new(PdfA2b: false, PdfUA1: false);

    [Fact]
    [Spec("CNF-002/R1")]
    public void FileSpecification_NamesTheFileItsRelationshipAndDescription()
    {
        var document = Create(new EmbeddedFile("factur-x.xml", "text/xml", "Alternative", Xml) { Description = "Factur-X invoice" });

        var revision = document.Write(Plain);
        var specification = PdfObjects.Dictionary(revision, PdfObjects.Reference(Catalog(revision), "AF"));

        Assert.Matches(
            @"^<< /Type /Filespec /F \(factur-x\.xml\) /UF \(factur-x\.xml\) /EF << /F (\d+) 0 R /UF \1 0 R >> "
            + @"/AFRelationship /Alternative /Desc \(Factur-X invoice\) >>$",
            specification);
    }

    [Fact]
    [Spec("CNF-002/R1")]
    public void EmbeddedFileStream_DeclaresTypeSizeChecksumAndDate()
    {
        var document = Create(new EmbeddedFile("factur-x.xml", "text/xml", "Data", Xml)
        {
            Modified = new DateTimeOffset(2026, 1, 31, 9, 30, 15, TimeSpan.FromMinutes(90)),
        });

        var revision = document.Write(Plain);
        var file = FileNumber(revision, PdfObjects.Reference(Catalog(revision), "AF"));
        var dictionary = PdfObjects.Dictionary(revision, file);

        Assert.StartsWith(
            $"<< /Type /EmbeddedFile /Subtype /text#2Fxml /Params << /Size {Xml.Length} /CheckSum ", dictionary, StringComparison.Ordinal);
        Assert.Contains($"/CheckSum <{Convert.ToHexString(Md5.Hash(Xml))}>", dictionary, StringComparison.Ordinal);
        Assert.Contains("/ModDate (D:20260131093015+01'30)", dictionary, StringComparison.Ordinal);
        Assert.Contains("/Filter /FlateDecode", dictionary, StringComparison.Ordinal);
        Assert.Equal(Xml, PdfObjects.Stream(revision, file));
    }

    [Theory]
    [Spec("CNF-002/R1")]
    [InlineData(0, "D:20260301120000Z")]
    [InlineData(-300, "D:20260301120000-05'00")]
    public void ModificationDate_KeepsTheOffset(int offsetMinutes, string expected)
    {
        var modified = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.FromMinutes(offsetMinutes));
        var document = Create(new EmbeddedFile("a.txt", "text/plain", "Data", Xml) { Modified = modified });

        Assert.Contains($"/ModDate ({expected})", CosText.Latin1(document.Write(Plain).Bytes), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-002/R1")]
    public void ModificationDate_FallsBackToTheDocumentAndThenToTheEpoch()
    {
        var document = Create(new EmbeddedFile("a.txt", "text/plain", "Data", Xml));
        Assert.Contains("/ModDate (D:19700101000000Z)", CosText.Latin1(document.Write(Plain).Bytes), StringComparison.Ordinal);

        document = Create(new EmbeddedFile("a.txt", "text/plain", "Data", Xml));
        document.Modified = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.Contains("/ModDate (D:20260201000000Z)", CosText.Latin1(document.Write(Plain).Bytes), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-002/R1")]
    public void Catalog_ListsNamesSortedByBytesAndAssociatedFilesInDocumentOrder()
    {
        var document = Create(
            new EmbeddedFile("b.txt", "text/plain", "Data", Xml),
            new EmbeddedFile("Ünïcode €.txt", "text/plain", "Source", Xml),
            new EmbeddedFile("a.txt", "text/plain", "Supplement", Xml),
            new EmbeddedFile("a", "text/plain", "Unspecified", Xml));

        var revision = document.Write(Plain);
        var catalog = Catalog(revision);

        // A UTF-16 name starts with 0xFE and therefore sorts after ASCII names.
        var names = Regex.Match(catalog, @"/Names << /EmbeddedFiles << /Names \[(?<names>[^\]]*)\]").Groups["names"].Value;
        var tree = Regex.Matches(names, @"(?<name>\([^)]*\)|<[0-9A-F]+>) (?<ref>\d+) 0 R");
        Assert.Equal(
            ["(a)", "(a.txt)", "(b.txt)", "<FEFF00DC006E00EF0063006F00640065002020AC002E007400780074>"],
            tree.Select(static m => m.Groups["name"].Value));

        var associated = Regex.Match(catalog, @"/AF \[(?<refs>[^\]]*)\]").Groups["refs"].Value;
        var order = Regex.Matches(associated, @"(\d+) 0 R").Select(m => PdfObjects.Dictionary(revision, int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(
            ["Data", "Source", "Supplement", "Unspecified"],
            order.Select(static body => Regex.Match(body, @"/AFRelationship /(\w+)").Groups[1].Value));
    }

    [Fact]
    [Spec("CNF-002/R1")]
    public void WithoutAttachments_TheCatalogHasNeitherNamesNorAssociatedFiles()
    {
        var catalog = Catalog(Create().Write(Plain));

        Assert.DoesNotContain("/Names", catalog, StringComparison.Ordinal);
        Assert.DoesNotContain("/AF", catalog, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-002/R1")]
    public void AttachedFiles_AreReadBackByAnIndependentParser()
    {
        var bytes = Create(new EmbeddedFile("factur-x.xml", "text/xml", "Data", Xml)).Write(Plain).Bytes.ToArray();

        using var pdf = PdfDocument.Open(bytes);
        Assert.True(pdf.Advanced.TryGetEmbeddedFiles(out var files));
        var file = Assert.Single(files);
        Assert.Equal("factur-x.xml", file.Name);
        Assert.Equal(Xml, file.Memory.ToArray());
    }

    private static DocumentBuilder Create(params EmbeddedFile[] files)
    {
        var document = new DocumentBuilder();
        document.AddPage(100, 100);
        document.Attachments.AddRange(files);
        return document;
    }

    private static int FileNumber(CosRevision revision, int specification) =>
        int.Parse(Regex.Match(PdfObjects.Dictionary(revision, specification), @"/EF << /F (\d+) 0 R").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

    private static string Catalog(CosRevision revision) =>
        Regex.Match(CosText.Latin1(revision.Bytes), @"<< /Type /Catalog [^\n]*").Value;
}
