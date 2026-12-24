using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Conformance;
using SmartPdf.Tests.Fonts;
using SmartPdf.Tests.Imaging;
using SmartPdf.Tests.Showcase;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>Embedded files, PDF/A-3b, PDF/A-4 and PDF/UA-2 against veraPDF and qpdf.</summary>
public sealed class Pdf20AndFacturXConformanceTests
{
    private const ConformanceProfile A3UA1 = ConformanceProfile.PdfA3b | ConformanceProfile.PdfUA1;
    private const ConformanceProfile A4UA2 = ConformanceProfile.PdfA4 | ConformanceProfile.PdfUA2;

    // A shortened Cross Industry Invoice. The validators check the container, not the invoice.
    private static readonly byte[] InvoiceXml = Encoding.UTF8.GetBytes(
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
        + "<rsm:CrossIndustryInvoice xmlns:rsm=\"urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100\"/>\n");

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R1")]
    public void EveryRelationshipAndName_PassesPdfA3bAndQpdf()
    {
        var document = SampleReport.Create();
        foreach (var relationship in Enum.GetNames<AttachmentRelationship>())
        {
            document.Attachments.Add(Embedded($"{relationship}.xml", relationship));
        }

        document.Attachments.Add(Embedded("Ünïcode €.csv", "Data") with { MimeType = "application/vnd.ms-excel", Description = null });
        document.Attachments.Add(Embedded("empty.bin", "Unspecified") with { MimeType = "application/octet-stream", Data = Array.Empty<byte>() });

        var pdf = Render(document, A3UA1);

        Assert.Empty(VeraPdf.Failures(pdf, "3b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("qpdf")]
    [Spec("CNF-002/R1")]
    public void Qpdf_ListsAndExtractsTheAttachment()
    {
        var document = SampleReport.Create();
        document.Attachments.Add(Embedded("factur-x.xml", "Alternative"));

        PdfValidators.WithFile(Render(document, ConformanceProfile.PdfA3b), static path =>
        {
            var qpdf = PdfValidators.Tool("qpdf");
            var (listExit, list, listError) = ValidatorToolchain.Run(qpdf, "--list-attachments", "--verbose", path);
            var (showExit, content, showError) = ValidatorToolchain.Run(qpdf, "--show-attachment=factur-x.xml", path);

            Assert.True(listExit == 0, listError);
            Assert.Contains("factur-x.xml", list, StringComparison.Ordinal);
            Assert.Contains("text/xml", list, StringComparison.Ordinal);
            Assert.True(showExit == 0, showError);
            Assert.Equal(Encoding.UTF8.GetString(InvoiceXml), content);
        });
    }

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R2")]
    [Spec("CNF-002/R4")]
    public void FacturXInvoice_PassesPdfA3bAndPdfUA1()
    {
        foreach (var relationship in new[] { AttachmentRelationship.Alternative, AttachmentRelationship.Data })
        {
            var pdf = Render(Invoice(A3UA1, relationship));

            Assert.Empty(VeraPdf.Failures(pdf, "3b"));
            Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
            PdfValidators.AssertQpdfClean(pdf);
        }
    }

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R3")]
    public void PdfA4_PassesVeraPdfAndQpdf()
    {
        foreach (var pdf in new[]
        {
            Render(SampleReport.Create(), ConformanceProfile.PdfA4),
            Render(Invoice(ConformanceProfile.PdfA4)),
            Render(Rich(ConformanceProfile.PdfA4)),
        })
        {
            Assert.StartsWith("%PDF-2.0\n", Encoding.Latin1.GetString(pdf.Bytes.Span[..9]), StringComparison.Ordinal);
            Assert.Empty(VeraPdf.Failures(pdf, "4"));
            PdfValidators.AssertQpdfClean(pdf);
        }
    }

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R4")]
    public void PdfUA2_PassesVeraPdfAndQpdf()
    {
        var withAttachment = SampleReport.Create();
        withAttachment.Attachments.Add(Embedded("data.xml", "Data"));

        foreach (var pdf in new[]
        {
            Render(SampleReport.Create(), ConformanceProfile.PdfUA2),
            Render(withAttachment, ConformanceProfile.PdfUA2),
            Render(Invoice(ConformanceProfile.PdfUA2, AttachmentRelationship.Alternative)),
            Render(Rich(ConformanceProfile.PdfUA2)),
        })
        {
            Assert.Empty(VeraPdf.Failures(pdf, "ua2"));
            PdfValidators.AssertQpdfClean(pdf);
        }
    }

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R3")]
    [Spec("CNF-002/R4")]
    public void PdfA4WithPdfUA2_PassesBothAndQpdf()
    {
        foreach (var pdf in new[]
        {
            Render(SampleReport.Create(), A4UA2),
            Render(Invoice(A4UA2)),
            Render(Rich(A4UA2)),
        })
        {
            Assert.Empty(VeraPdf.Failures(pdf, "4"));
            Assert.Empty(VeraPdf.Failures(pdf, "ua2"));
            PdfValidators.AssertQpdfClean(pdf);
        }
    }

    [ValidatorFact("pdftotext")]
    [Spec("CNF-002/R4")]
    public void PdfA4WithPdfUA2_KeepsTheTextExactly() => PdfValidators.WithFile(Render(SampleReport.Create(), A4UA2), static path =>
    {
        var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", path, "-");

        Assert.True(exitCode == 0, error);
        Assert.Empty(error);
        Assert.Equal(
            [SampleReport.Heading, SampleReport.Paragraph, SampleReport.SharedGlyph, SampleReport.Unicode, SampleReport.Footer],
            output.Split(['\n', '\f'], StringSplitOptions.RemoveEmptyEntries));
    });

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R5")]
    public void AttachmentInPdfA2b_FailsVeraPdfAndPreflight() => AssertNegative(
        static d => d.Attachments.Add(Embedded("factur-x.xml", "Alternative")),
        ConformanceProfile.PdfA2b, "SPDF-ATT-004", "2b", "6.8/5");

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R5")]
    public void AttachmentInPdfA4_FailsVeraPdfAndPreflight() => AssertNegative(
        static d => d.Attachments.Add(Embedded("factur-x.xml", "Alternative")),
        ConformanceProfile.PdfA4, "SPDF-ATT-004", "4", "6.9/3");

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R5")]
    public void InvalidMimeType_FailsVeraPdfAndPreflight() => AssertNegative(
        static d => d.Attachments.Add(Embedded("a.xml", "Data") with { MimeType = "xml" }),
        ConformanceProfile.PdfA3b, "SPDF-ATT-002", "3b", "6.8/1");

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R5")]
    public void AttachmentWithoutDescription_FailsPdfUA2AndPreflight() => AssertNegative(
        static d => d.Attachments.Add(Embedded("a.xml", "Data") with { Description = null }),
        ConformanceProfile.PdfUA2, "SPDF-ATT-005", "ua2", "8.14.1/1");

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R5")]
    public void MissingGlyph_FailsPdfA3bPdfA4AndPdfUA2()
    {
        static void Break(DocumentBuilder document)
        {
            document.Pages[0].BeginElement(document.Structure.Add(StructureRole.P));
            SampleReport.Show(document.Pages[0], "中", TestFonts.NotoSans, 12, 100);
            document.Pages[0].End();
        }

        AssertNegative(Break, ConformanceProfile.PdfA3b, "SPDF-FNT-001", "3b", "6.2.11.8/1");
        AssertNegative(Break, ConformanceProfile.PdfA4, "SPDF-FNT-001", "4", "6.2.10.9/1");
        AssertNegative(Break, ConformanceProfile.PdfUA2, "SPDF-FNT-001", "ua2", "8.4.5.9/1");
    }

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R5")]
    public void UnmarkedContent_FailsPdfUA2AndPreflight() => AssertNegative(
        static d => d.Pages[0].FillRectangle(0, 0, 10, 10), ConformanceProfile.PdfUA2, "SPDF-UA-003", "ua2", "8.2.2/1");

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R5")]
    public void MissingTitle_FailsPdfUA2AndPreflight() => AssertNegative(
        static d => d.Title = null, ConformanceProfile.PdfUA2, "SPDF-UA-001", "ua2", "8.11.1/1", "8.11.2/1");

    [ValidatorFact("verapdf")]
    [Spec("CNF-002/R5")]
    public void PrivateUseAlternativeText_FailsPdfUA2AndPreflight() => AssertNegative(
        static d =>
        {
            d.Pages[0].BeginElement(d.Structure.Add(StructureRole.Figure, "\uE000"));
            d.Pages[0].FillRectangle(56, 600, 10, 10);
            d.Pages[0].End();
        },
        ConformanceProfile.PdfUA2, "SPDF-UA-008", "ua2", "8.4.3/3");

    private static void AssertNegative(
        Action<DocumentBuilder> breakIt,
        ConformanceProfile profile,
        string code,
        string flavour,
        params string[] clauses)
    {
        var document = SampleReport.Create();
        breakIt(document);

        var checkedResult = ConformanceRenderer.Render(document, profile);
        Assert.Equal(code, Assert.Single(checkedResult.Diagnostics).Code);
        Assert.Null(checkedResult.Pdf);

        var bypassed = ConformanceRenderer.Render(document, profile, preflight: false);
        Assert.Equal(clauses.Order(StringComparer.Ordinal), VeraPdf.Failures(bypassed.Pdf!, flavour).Order(StringComparer.Ordinal));
    }

    private static EmbeddedFile Embedded(string name, string relationship) =>
        new(name, "text/xml", relationship, InvoiceXml) { Description = "Invoice data", Modified = new DateTimeOffset(2026, 1, 31, 9, 30, 0, TimeSpan.FromHours(1)) };

    // The showcase invoice, rendered from JSON as an application would, with or without the XML.
    private static PdfDocument Invoice(ConformanceProfile profile, AttachmentRelationship? relationship = null)
    {
        var document = InvoiceShowcase.Create() with { Conformance = [profile] };
        return relationship is not { } related
            ? document
            : document with
            {
                Resources = ResourceMap.Create([.. document.Resources, new("facturx", ResourceSource.Inline(InvoiceXml))]),
                Attachments =
                [
                    new Attachment("facturx")
                    {
                        Name = "factur-x.xml",
                        MimeType = "text/xml",
                        Relationship = related,
                        Description = "Factur-X invoice",
                    },
                ],
            };
    }

    // What the invoice lacks: a figure, nested unordered lists, row headers, a link in a repeated header and skipped headings.
    private static PdfDocument Rich(ConformanceProfile profile)
    {
        var document = InvoiceShowcase.Create() with { Conformance = [profile] };
        var link = new Link("Site") { Uri = "https://example.com" };
        return document with
        {
            Resources = ResourceMap.Create([.. document.Resources, new("logo", ResourceSource.Inline(TestPng.Encode(4, 4, TestPng.Rgba, 8, static (x, y) => [x * 60, y * 60, 128, 200])))]),
            Sections =
            [
                new Section
                {
                    Header = new Paragraph([link]),
                    Content =
                    [
                        new Heading(1, ["Linked ", new Link("heading") { Uri = "https://example.com/h" }]),
                        new Image("logo") { Alt = "Company logo", Width = Length.Pt(80) },
                        new Image("logo") { Alt = AltText.Decorative, Width = Length.Pt(20) },
                        new List([new ListItem([new Paragraph("Outer"), new List([new ListItem([new Paragraph("Inner"), new List(["Third"])])])])]),
                        new List(["First", "Second"]) { Ordered = true },
                        new Table([new TableRow(["", "Q1"]), new TableRow(["Revenue", "4,2"]), new TableRow([new TableCell("Note") { ColSpan = 2 }])])
                        {
                            HeaderRows = 1,
                            HeaderColumns = 1,
                        },
                        new Paragraph([new Strong(["bold ", new Emphasis("both")]), new Link("a link") { Uri = "https://example.com/a" }]),
                        new Heading(3, "Skipped") { BreakBefore = true },
                        new Paragraph("Second page"),
                    ],
                },
            ],
        };
    }

    private static CosRevision Render(PdfDocument document)
    {
        var result = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(document), InvoiceShowcase.Options);
        Assert.Empty(result.Diagnostics);
        return new CosRevision(result.Pdf, 0, 0, [], []);
    }

    private static CosRevision Render(DocumentBuilder document, ConformanceProfile profile)
    {
        var result = ConformanceRenderer.Render(document, profile);
        Assert.Empty(result.Diagnostics);
        return result.Pdf!;
    }
}
