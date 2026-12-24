using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using SmartPdf.Tests.Showcase;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>Form fields and Factur-X against veraPDF, qpdf and MuPDF.</summary>
public sealed class AcroFormAndFacturXConformanceTests
{
    private const ConformanceProfile A2UA1 = ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1;

    private static readonly RenderOptions Options = new() { DefaultFont = TestFonts.NotoSans };

    // A shortened Cross Industry Invoice. The validators check the container, not the invoice.
    private static readonly byte[] InvoiceXml = Encoding.UTF8.GetBytes(
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
        + "<rsm:CrossIndustryInvoice xmlns:rsm=\"urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100\"/>\n");

    [ValidatorFact("verapdf")]
    [Spec("DOC-003/R1")]
    [Spec("DOC-003/R2")]
    public void Forms_PassPdfA2bPdfUA1AndQpdf()
    {
        var pdf = Render(Form(A2UA1));

        Assert.Empty(VeraPdf.Failures(pdf, "2b"));
        Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
        PdfValidators.AssertQpdfClean(pdf);
    }

    [ValidatorFact("verapdf")]
    [Spec("DOC-003/R1")]
    [Spec("DOC-003/R2")]
    public void Forms_PassPdfA3bPdfA4AndPdfUA2()
    {
        foreach (var (profiles, flavours) in new (ConformanceProfile, string[])[]
        {
            (ConformanceProfile.PdfA3b | ConformanceProfile.PdfUA1, ["3b", "ua1"]),
            (ConformanceProfile.PdfA4 | ConformanceProfile.PdfUA2, ["4", "ua2"]),
        })
        {
            var pdf = Render(Form(profiles));

            foreach (var flavour in flavours)
            {
                Assert.Empty(VeraPdf.Failures(pdf, flavour));
            }

            PdfValidators.AssertQpdfClean(pdf);
        }
    }

    [ValidatorFact("qpdf")]
    [Spec("DOC-003/R1")]
    public void Qpdf_ReadsTheFields() => PdfValidators.WithFile(Render(Form(A2UA1)), static path =>
    {
        var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("qpdf"), "--json", "--json-key=acroform", path);

        Assert.True(exitCode == 0, error);
        Assert.Contains("\"fullname\": \"name\"", output, StringComparison.Ordinal);
        Assert.Contains("\"value\": \"u:Ada Lovelace\"", output, StringComparison.Ordinal);
        Assert.Contains("\"fullname\": \"newsletter\"", output, StringComparison.Ordinal);
        Assert.Contains("\"ischeckbox\": true", output, StringComparison.Ordinal);
        Assert.Contains("\"ischoice\": true", output, StringComparison.Ordinal);
        Assert.Contains("\"needappearances\": false", output, StringComparison.Ordinal);
    });

    [ValidatorFact("mutool")]
    [Spec("DOC-003/R3")]
    public void Mutool_DrawsTheAppearances()
    {
        // Fields without labels, so the boxes are at known places: a 300 x 200 pt page with 20 pt margins.
        PdfDocument Page(bool filled) => new()
        {
            Title = "Fields",
            Language = "en",
            Theme = new Theme { Text = new TextStyle { FontSize = 20, LineHeight = 1.2 } },
            Sections =
            [
                new Section
                {
                    Page = new PageSetup { Size = new PageSize { Width = Length.Pt(300), Height = Length.Pt(200) }, Margin = Edges.All(Length.Pt(20)) },
                    Content =
                    [
                        new TextField("a") { Value = filled ? "MMMMMMMM" : null, Width = Length.Pt(200) },
                        new CheckBox("b") { Checked = filled, Size = Length.Pt(40) },
                        new Dropdown("c") { Options = ["MMMMMMMM"], Selected = filled ? "MMMMMMMM" : null, Width = Length.Pt(200) },
                    ],
                },
            ],
        };

        var (filledPage, emptyPage) = (MuPdf.Render(Render(Page(true))), MuPdf.Render(Render(Page(false))));

        // The text field is 28 pt high below the top margin, the check box 40, the dropdown 28.
        Assert.True(Dark(filledPage, 22, 200 - 48, 180, 28) > 200, "The text field value is not visible.");
        Assert.Equal(0, Dark(emptyPage, 22, 200 - 47, 180, 26));
        Assert.True(Dark(filledPage, 23, 200 - 85, 34, 34) > 40, "The check mark is not visible.");
        Assert.Equal(0, Dark(emptyPage, 23, 200 - 85, 34, 34));
        Assert.True(Dark(filledPage, 22, 200 - 116, 170, 28) > 200, "The dropdown selection is not visible.");
        Assert.Equal(0, Dark(emptyPage, 22, 200 - 115, 170, 26));

        // Both check boxes have a border.
        Assert.True(Dark(emptyPage, 19, 200 - 88, 42, 40, threshold: 200) > 80, "The empty check box has no border.");
    }

    [ValidatorFact("verapdf")]
    [Spec("DOC-003/R4")]
    public void FacturXInvoice_PassesPdfA3bPdfUA1AndQpdf()
    {
        foreach (var level in Enum.GetValues<FacturXConformanceLevel>())
        {
            var pdf = Render(Invoice(level));

            Assert.Empty(VeraPdf.Failures(pdf, "3b"));
            Assert.Empty(VeraPdf.Failures(pdf, "ua1"));
            PdfValidators.AssertQpdfClean(pdf);
        }

        var plain = Render(Invoice(FacturXConformanceLevel.EN16931) with { Conformance = [ConformanceProfile.PdfA3b] });
        Assert.Empty(VeraPdf.Failures(plain, "3b"));
        PdfValidators.AssertQpdfClean(plain);
    }

    private static int Dark(MuPdf page, int left, int bottom, int width, int height, int threshold = 128)
    {
        var count = 0;
        for (var x = left; x < left + width; x++)
        {
            for (var y = bottom; y < bottom + height; y++)
            {
                var (red, green, blue) = page.At(x, y);
                if ((red + green + blue) / 3 < threshold)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static PdfDocument Form(ConformanceProfile profiles) => new()
    {
        Title = "Registration",
        Language = "en",
        Conformance = [.. Enum.GetValues<ConformanceProfile>().Where(p => p != ConformanceProfile.None && profiles.HasFlag(p))],
        Sections =
        [
            new Section
            {
                Content =
                [
                    new Heading(1, "Registration"),
                    new TextField("name") { Label = "Full name", Value = "Ada Lovelace", Required = true, MaxLength = 40 },
                    new TextField("mail") { Label = "Email", Placeholder = "you@example.com" },
                    new TextField("notes") { Label = "Notes", Value = "Zürich — 1,440.00 €\nSecond line", Multiline = true },
                    new TextField("id") { Label = "Customer number", Value = "1/2 and 1\u22152", ReadOnly = true },
                    new CheckBox("newsletter") { Label = "Send me the newsletter", Checked = true },
                    new CheckBox("terms") { Label = "I accept the terms" },
                    new Dropdown("country") { Label = "Country", Options = ["Germany", "Austria", "Switzerland"], Selected = "Austria", Width = Length.Pt(200) },
                    new Dropdown("plan") { Label = "Plan", Options = ["Basic", "Pro"] },
                    new Table([new TableRow([new TableCell("Attendance"), new TableCell([new CheckBox("day1") { Label = "Day one" }])])]),
                    new Paragraph([new Link("Privacy") { Uri = "https://example.com/privacy" }]),
                ],
            },
        ],
    };

    private static PdfDocument Invoice(FacturXConformanceLevel level)
    {
        var document = InvoiceShowcase.Create();
        return document with
        {
            Conformance = [ConformanceProfile.PdfA3b, ConformanceProfile.PdfUA1],
            FacturX = new FacturXMetadata { ConformanceLevel = level },
            Resources = ResourceMap.Create([.. document.Resources, new("facturx", ResourceSource.Inline(InvoiceXml))]),
            Attachments =
            [
                new Attachment("facturx")
                {
                    Name = "factur-x.xml",
                    MimeType = "text/xml",
                    Relationship = AttachmentRelationship.Alternative,
                    Description = "Factur-X invoice",
                },
            ],
        };
    }

    private static CosRevision Render(PdfDocument document)
    {
        var options = document.FacturX is null ? Options : InvoiceShowcase.Options;
        var result = SmartPdfRenderer.RenderJson(SmartPdfJson.ToJson(document), options);
        Assert.Empty(result.Diagnostics);
        return new CosRevision(result.Pdf, 0, 0, [], []);
    }
}
