using System.Buffers.Binary;
using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Tests.Conformance;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Fonts;
using UglyToad.PdfPig;
using Xunit;

namespace SmartPdf.Tests.Document;

public sealed partial class DocumentBuilderTests
{
    private static readonly DocumentSettings Both = new(PdfA2b: true, PdfUA1: true);
    private static readonly DocumentSettings Neither = new(PdfA2b: false, PdfUA1: false);

    [Fact]
    [Spec("CNF-001/R3")]
    public void Catalog_CarriesTheAccessibilityEntries()
    {
        var catalog = Catalog(SampleReport.Create().Write(Both));

        Assert.Contains("/Lang (de-DE)", catalog, StringComparison.Ordinal);
        Assert.Contains("/MarkInfo << /Marked true >>", catalog, StringComparison.Ordinal);
        Assert.Contains("/ViewerPreferences << /DisplayDocTitle true >>", catalog, StringComparison.Ordinal);
        Assert.Matches(@"/StructTreeRoot \d+ 0 R", catalog);
        Assert.Matches(@"/Metadata \d+ 0 R", catalog);
    }

    [Fact]
    [Spec("CNF-001/R3")]
    public void WithoutProfileTitleOrTags_TheCatalogStaysMinimal()
    {
        var document = new DocumentBuilder();
        document.AddPage(100, 100);

        var catalog = Catalog(document.Write(Neither));

        Assert.DoesNotContain("/OutputIntents", catalog, StringComparison.Ordinal);
        Assert.DoesNotContain("/MarkInfo", catalog, StringComparison.Ordinal);
        Assert.DoesNotContain("/StructTreeRoot", catalog, StringComparison.Ordinal);
        Assert.DoesNotContain("/ViewerPreferences", catalog, StringComparison.Ordinal);
        Assert.DoesNotContain("/Lang", catalog, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-001/R1")]
    public void Metadata_IsAnUncompressedXmlStream()
    {
        var revision = SampleReport.Create().Write(Both);

        var metadata = PdfObjects.Dictionary(revision, PdfObjects.Reference(Catalog(revision), "Metadata"));

        Assert.Matches(@"^<< /Type /Metadata /Subtype /XML /Length \d+ >>$", metadata);
    }

    [Fact]
    [Spec("CNF-001/R2")]
    public void OutputIntent_EmbedsTheSrgbProfile()
    {
        var revision = SampleReport.Create().Write(Both);

        var intent = PdfObjects.Dictionary(revision, PdfObjects.Reference(Catalog(revision), "OutputIntents"));
        var profile = PdfObjects.Reference(intent, "DestOutputProfile");
        var icc = PdfObjects.Stream(revision, profile);

        Assert.Contains("/Type /OutputIntent /S /GTS_PDFA1 /OutputConditionIdentifier (sRGB IEC61966-2.1)", intent, StringComparison.Ordinal);
        Assert.Contains("/N 3", PdfObjects.Dictionary(revision, profile), StringComparison.Ordinal);
        Assert.Equal((uint)icc.Length, BinaryPrimitives.ReadUInt32BigEndian(icc));
        Assert.Equal("mntrRGB XYZ ", CosText.Latin1(icc.AsMemory(12, 12)));
        Assert.Equal("acsp", CosText.Latin1(icc.AsMemory(36, 4)));
    }

    [Fact]
    [Spec("CNF-001/R2")]
    public void TrailerId_IsDeterministicAndFollowsTheContent()
    {
        var other = SampleReport.Create();
        other.Title = "Other";

        var first = SampleReport.Create().Write(Both);

        Assert.Equal(first.Bytes.ToArray(), SampleReport.Create().Write(Both).Bytes.ToArray());
        Assert.NotEqual(Id(first), Id(other.Write(Both)));
    }

    [Fact]
    [Spec("CNF-001/R4")]
    public void StructureTree_LinksEveryMarkedSequenceBothWays()
    {
        var document = SampleReport.Create();
        var second = document.AddPage(595, 842);
        var continued = document.Structure.Add(StructureRole.P);
        document.Pages[0].BeginElement(continued);
        SampleReport.Show(document.Pages[0], "across", TestFonts.NotoSans, 12, 100);
        document.Pages[0].End();
        second.BeginElement(continued);
        SampleReport.Show(second, "pages", TestFonts.NotoSans, 12, 700);
        second.End();

        var revision = document.Write(Both);

        var root = PdfObjects.Reference(Catalog(revision), "StructTreeRoot");
        var tree = PdfObjects.Dictionary(revision, root);
        var documentElement = PdfObjects.Reference(tree, "K");
        Assert.Contains("/ParentTreeNextKey 2", tree, StringComparison.Ordinal);
        Assert.Contains($"/S /Document /P {root} 0 R", PdfObjects.Dictionary(revision, documentElement), StringComparison.Ordinal);

        var pages = PageObjects(revision);
        var parentTree = Numbers().Match(PdfObjects.Dictionary(revision, PdfObjects.Reference(tree, "ParentTree"))).Groups["nums"].Value;
        var entries = Entry().Matches(parentTree).ToDictionary(static m => Number(m.Groups[1]), static m => Number(m.Groups[2]));
        Assert.Equal([0, 1], entries.Keys);

        var roles = new List<string>();
        foreach (var (key, array) in entries)
        {
            Assert.Contains($"/StructParents {key} /Tabs /S", PdfObjects.Dictionary(revision, pages[key]), StringComparison.Ordinal);

            // Entry n of the array is the element that owns MCID n on this page.
            var owners = References().Matches(PdfObjects.Dictionary(revision, array)).Select(static m => Number(m.Groups[1])).ToArray();
            for (var mcid = 0; mcid < owners.Length; mcid++)
            {
                var element = PdfObjects.Dictionary(revision, owners[mcid]);
                Assert.Contains($"<< /Type /MCR /Pg {pages[key]} 0 R /MCID {mcid} >>", element, StringComparison.Ordinal);
                roles.Add(Role().Match(element).Groups[1].Value);
                Assert.Contains($"/{roles[^1]} << /MCID {mcid} >> BDC", Content(revision, pages[key]), StringComparison.Ordinal);
            }
        }

        Assert.Equal(["H1", "P", "Span", "P", "P"], roles);
        Assert.Contains("/Artifact BMC", Content(revision, pages[0]), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("CNF-001/R4")]
    public void Figure_CarriesItsAlternativeText()
    {
        var document = new DocumentBuilder();
        var page = document.AddPage(100, 100);
        page.BeginElement(document.Structure.Add(StructureRole.Figure, "Ein Balken ü"));
        page.FillRectangle(10, 10, 80, 5);
        page.End();

        var text = CosText.Latin1(document.Write(Both).Bytes);

        Assert.Matches("/S /Figure /P \\d+ 0 R /Alt <FEFF00450069006E", text);
    }

    [Fact]
    [Spec("CNF-001/R4")]
    public void Pages_ListOnlyTheFontsTheyUse()
    {
        var document = new DocumentBuilder();
        var first = document.AddPage(100, 100);
        var second = document.AddPage(100, 100);
        SampleReport.Show(first, "a", TestFonts.NotoSans, 12, 50);
        SampleReport.Show(second, "b", TestFonts.DejaVuSansMono, 12, 50);
        SampleReport.Show(second, "c", TestFonts.NotoSans, 12, 20);

        var revision = document.Write(Neither);

        var pages = PageObjects(revision);
        Assert.Matches(@"/Font << /F1 \d+ 0 R >>", PdfObjects.Dictionary(revision, pages[0]));
        Assert.Matches(@"/Font << /F1 \d+ 0 R /F2 \d+ 0 R >>", PdfObjects.Dictionary(revision, pages[1]));
    }

    [Fact]
    [Spec("CNF-001/R4")]
    public void Elements_BelongToOneDocument()
    {
        var page = new DocumentBuilder().AddPage(100, 100);
        var foreign = new DocumentBuilder().Structure;

        Assert.Throws<ArgumentException>(() => page.BeginElement(foreign));
    }

    [Fact]
    [Spec("CNF-001/R4")]
    public void SampleReport_ParsesStrictlyWithPdfPig()
    {
        using var document = PdfDocument.Open(SampleReport.Create().Write(Both).Bytes.ToArray(), new ParsingOptions { UseLenientParsing = false });

        Assert.Equal(1, document.NumberOfPages);
    }

    private static string Catalog(CosRevision revision)
    {
        var root = Number(Regex.Match(CosText.Latin1(revision.Bytes), @"/Root (\d+) 0 R").Groups[1]);
        return PdfObjects.Dictionary(revision, root);
    }

    private static int[] PageObjects(CosRevision revision)
    {
        var tree = PdfObjects.Dictionary(revision, PdfObjects.Reference(Catalog(revision), "Pages"));
        return [.. References().Matches(Regex.Match(tree, @"/Kids \[([^\]]*)\]").Groups[1].Value).Select(static m => Number(m.Groups[1]))];
    }

    private static string Content(CosRevision revision, int page) =>
        CosText.Latin1(PdfObjects.Stream(revision, PdfObjects.Reference(PdfObjects.Dictionary(revision, page), "Contents")));

    private static string Id(CosRevision revision) => Regex.Match(CosText.Latin1(revision.Bytes), @"/ID \[[^\]]+\]").Value;

    private static int Number(Group group) => int.Parse(group.Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"/Nums \[(?<nums>[^\]]*)\]")]
    private static partial Regex Numbers();

    [GeneratedRegex(@"(\d+) (\d+) 0 R")]
    private static partial Regex Entry();

    [GeneratedRegex(@"(\d+) 0 R")]
    private static partial Regex References();

    [GeneratedRegex(@"/S /(\w+)")]
    private static partial Regex Role();
}
