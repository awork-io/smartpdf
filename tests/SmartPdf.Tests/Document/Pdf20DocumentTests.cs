using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Tests.Conformance;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;
using Xunit;

namespace SmartPdf.Tests.Document;

public sealed class Pdf20DocumentTests
{
    private static readonly XNamespace PdfAid = "http://www.aiim.org/pdfa/ns/id/";
    private static readonly XNamespace PdfUaId = "http://www.aiim.org/pdfua/ns/id/";
    private static readonly XNamespace Schema = "http://www.aiim.org/pdfa/ns/schema#";
    private static readonly XNamespace Property = "http://www.aiim.org/pdfa/ns/property#";

    private static readonly DocumentSettings PdfA3b = new(PdfA2b: false, PdfUA1: false) { PdfA3b = true };
    private static readonly DocumentSettings PdfA4 = new(PdfA2b: false, PdfUA1: false) { PdfA4 = true };
    private static readonly DocumentSettings PdfUA2 = new(PdfA2b: false, PdfUA1: false) { PdfUA2 = true };
    private static readonly DocumentSettings PdfA4UA2 = new(PdfA2b: false, PdfUA1: false) { PdfA4 = true, PdfUA2 = true };

    [Fact]
    [Spec("CNF-002/R2")]
    public void PdfA3b_DeclaresPartThreeLevelBWithAnOutputIntentInPdf17()
    {
        var revision = SampleReport.Create().Write(PdfA3b);
        var xmp = Xmp(SampleReport.Create(), PdfA3b);

        Assert.StartsWith("%PDF-1.7\n", CosText.Latin1(revision.Bytes), StringComparison.Ordinal);
        Assert.Equal("3", Value(xmp, PdfAid + "part"));
        Assert.Equal("B", Value(xmp, PdfAid + "conformance"));
        Assert.Empty(xmp.Descendants(PdfAid + "rev"));
        Assert.Contains("/OutputIntents", Catalog(revision), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-002/R3")]
    public void PdfA4_WritesPdf20WithRevisionAndNoConformanceLevel()
    {
        var revision = SampleReport.Create().Write(PdfA4);
        var xmp = Xmp(SampleReport.Create(), PdfA4);

        Assert.StartsWith("%PDF-2.0\n", CosText.Latin1(revision.Bytes), StringComparison.Ordinal);
        Assert.Equal("4", Value(xmp, PdfAid + "part"));
        Assert.Equal("2020", Value(xmp, PdfAid + "rev"));
        Assert.Empty(xmp.Descendants(PdfAid + "conformance"));
        Assert.Empty(xmp.Descendants(PdfUaId + "part"));
        Assert.Contains("/OutputIntents", Catalog(revision), StringComparison.Ordinal);
        var bytes = CosText.Latin1(revision.Bytes);
        Assert.DoesNotContain("/Info", bytes[bytes.LastIndexOf("\ntrailer\n", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-002/R4")]
    public void PdfUA2_DeclaresPartTwoWithoutPdfAEntries()
    {
        var revision = SampleReport.Create().Write(PdfUA2);
        var xmp = Xmp(SampleReport.Create(), PdfUA2);

        Assert.StartsWith("%PDF-2.0\n", CosText.Latin1(revision.Bytes), StringComparison.Ordinal);
        Assert.Equal("2", Value(xmp, PdfUaId + "part"));
        Assert.Equal("2024", Value(xmp, PdfUaId + "rev"));
        Assert.Empty(xmp.Descendants(PdfAid + "part"));
        Assert.Empty(xmp.Descendants(Schema + "prefix"));
        Assert.DoesNotContain("/OutputIntents", Catalog(revision), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-002/R4")]
    public void PdfA4WithPdfUA2_DescribesThePdfUaIdentificationSchema()
    {
        var xmp = Xmp(SampleReport.Create(), PdfA4UA2);

        Assert.Equal("4", Value(xmp, PdfAid + "part"));
        Assert.Equal("2", Value(xmp, PdfUaId + "part"));
        Assert.Equal("pdfuaid", Value(xmp, Schema + "prefix"));
        Assert.Equal(["part", "rev"], xmp.Descendants(Property + "name").Select(static e => e.Value));
    }

    [Fact]
    [Spec("CNF-002/R4")]
    public void Pdf20StructureTree_PutsEveryElementInThePdf20Namespace()
    {
        var pdf = CosText.Latin1(SampleReport.Create().Write(PdfUA2).Bytes);

        var declared = Regex.Match(pdf, @"/Type /StructTreeRoot .*?/Namespaces \[(\d+) 0 R\]");
        Assert.True(declared.Success);
        var number = declared.Groups[1].Value;
        Assert.Contains($"\n{number} 0 obj\n<< /Type /Namespace /NS (http://iso.org/pdf2/ssn) >>", pdf, StringComparison.Ordinal);

        var elements = Regex.Matches(pdf, @"<< /Type /StructElem [^\n]*");
        Assert.NotEmpty(elements);
        Assert.All(elements, element => Assert.Contains($"/NS {number} 0 R", element.Value, StringComparison.Ordinal));
    }

    [Fact]
    [Spec("CNF-002/R4")]
    public void Pdf17StructureTree_HasNoNamespaces()
    {
        var pdf = CosText.Latin1(SampleReport.Create().Write(new DocumentSettings(PdfA2b: false, PdfUA1: true)).Bytes);

        Assert.DoesNotContain("/Namespace", pdf, StringComparison.Ordinal);
        Assert.DoesNotContain("/NS ", pdf, StringComparison.Ordinal);
    }

    [Theory]
    [Spec("CNF-002/R4")]
    [InlineData(true, "/ListNumbering /Unordered")]
    [InlineData(false, "/ListNumbering /None")]
    public void UnnumberedLists_AreUnorderedInPdf20Only(bool pdf20, string expected)
    {
        var document = SampleReport.Create();
        var list = document.Structure.Add(StructureRole.L);
        list.Attributes = new CosDictionary { ["O"] = new CosName("List"), ["ListNumbering"] = new CosName("None") };

        var pdf = CosText.Latin1(document.Write(pdf20 ? PdfUA2 : new DocumentSettings(PdfA2b: false, PdfUA1: true)).Bytes);

        Assert.Contains($"/A << /O /List {expected} >>", pdf, StringComparison.Ordinal);

        // The document model keeps what layout wrote.
        Assert.Equal("None", list.Attributes["ListNumbering"].ToString());
    }

    [Theory]
    [Spec("CNF-002/R4")]
    [InlineData(true)]
    [InlineData(false)]
    public void Bookmarks_UseStructureDestinationsWithPdfUA2Only(bool ua2)
    {
        var document = SampleReport.Create();
        var heading = document.Structure.Kids.OfType<StructureElement>().First();
        document.Outlines.Add(new OutlineEntry(1, "Start", 0, 56, 780) { Element = heading });

        var revision = document.Write(ua2 ? PdfUA2 : PdfA4);
        var item = PdfObjects.Dictionary(revision, PdfObjects.Reference(PdfObjects.Dictionary(revision, PdfObjects.Reference(Catalog(revision), "Outlines")), "First"));

        if (ua2)
        {
            Assert.DoesNotContain("/Dest", item, StringComparison.Ordinal);
            var action = Regex.Match(item, @"/A << /Type /Action /S /GoTo /D \[(\d+) 0 R /XYZ 56 780 null\] /SD \[(\d+) 0 R /XYZ 56 780 null\] >>");
            Assert.True(action.Success, item);
            Assert.Contains("/Type /Page ", PdfObjects.Dictionary(revision, int.Parse(action.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)), StringComparison.Ordinal);
            Assert.Contains("/S /H1 ", PdfObjects.Dictionary(revision, int.Parse(action.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)), StringComparison.Ordinal);
        }
        else
        {
            Assert.Matches(@"/Dest \[\d+ 0 R /XYZ 56 780 null\]", item);
            Assert.DoesNotContain("/SD", item, StringComparison.Ordinal);
        }
    }

    private static XDocument Xmp(DocumentBuilder document, DocumentSettings settings) =>
        XDocument.Parse(Encoding.UTF8.GetString(XmpMetadata.Create(document, settings)));

    private static string Value(XDocument xmp, XName name) => Assert.Single(xmp.Descendants(name)).Value.Trim();

    private static string Catalog(CosRevision revision) =>
        Regex.Match(CosText.Latin1(revision.Bytes), @"<< /Type /Catalog [^\n]*").Value;
}
