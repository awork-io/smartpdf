using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using Xunit;
using static SmartPdf.Tests.Operations.OperationDocuments;

namespace SmartPdf.Tests.Operations;

/// <summary>
/// <c>CheckPdfA3b</c> on a compliant file with one thing broken at a time. The conformance tests ask veraPDF about
/// the same files.
/// </summary>
public sealed class PdfA3bCheckTests
{
    [Fact]
    [Spec("DOC-005/R3")]
    public void Check_AcceptsTheResultOfAttachAndARenderedPdfA3b()
    {
        var rendered = Pdf.Render(new SmartPdf.Core.Model.PdfDocument
        {
            Title = "Archive",
            Language = "en",
            Conformance = [ConformanceProfile.PdfA3b],
            Sections = [new Section { Content = [new Paragraph("Archive")] }],
        });

        Assert.Empty(PdfOperations.CheckPdfA3b(rendered.Pdf));
        Assert.Empty(PdfOperations.CheckPdfA3b(PdfA3bCases.Compliant()));
    }

    [Fact]
    [Spec("DOC-005/R3")]
    public void Check_ReportsWhatAPlainInvoiceLacks()
    {
        var diagnostics = PdfOperations.CheckPdfA3b(InvoicePdfs.Plain());

        Assert.Equal(
            ["SPDF-PDFA-003 /pdf/catalog/metadata", "SPDF-PDFA-006 /pdf/pages/0/annotations/0", "SPDF-PDFA-004 /pdf/catalog/outputIntents"],
            diagnostics.Select(static d => $"{d.Code} {d.Path}"));
        Assert.All(diagnostics, static d => Assert.Equal(
            (DiagnosticSeverity.Error, "DOC-005/R3"), (d.Severity, d.RequirementId)));
        Assert.All(diagnostics, static d => Assert.False(string.IsNullOrWhiteSpace(d.FixHint)));
    }

    [Fact]
    [Spec("DOC-005/R3")]
    public void Check_FindsEveryBrokenRule()
    {
        foreach (var (name, pdf, code, path) in PdfA3bCases.Broken())
        {
            var diagnostics = PdfOperations.CheckPdfA3b(pdf);

            Assert.True(
                diagnostics.Count == 1 && diagnostics[0].Code == code && diagnostics[0].Path.StartsWith(path, StringComparison.Ordinal),
                $"{name}: expected {code} at {path}, got {string.Join("; ", diagnostics.Select(static d => $"{d.Code} {d.Path} {d.Message}"))}");
        }
    }

    [Fact]
    [Spec("DOC-005/R3")]
    public void Check_DoesNotTakeResourceNamesForScriptsOrFiles()
    {
        var pdf = InvoicePdfs.ChangedPage(PdfA3bCases.Compliant(), 1, static (document, page) =>
        {
            var resources = InvoicePdfs.Without((CosDictionary)document.Resolve(page["Resources"]));
            var fonts = InvoicePdfs.Without((CosDictionary)document.Resolve(resources["Font"]));
            var font = fonts.First().Value;
            fonts["JS"] = font;
            fonts["EF"] = font;
            resources["Font"] = fonts;
            page["Resources"] = resources;
        });

        Assert.Empty(PdfOperations.CheckPdfA3b(pdf));
    }

    [Fact]
    [Spec("DOC-005/R3")]
    public void Check_FollowsALongChainOfFontsWithoutRunningOutOfStack()
    {
        var pdf = InvoicePdfs.Changed(PdfA3bCases.Compliant(), static (document, write) =>
        {
            CosObject next = new CosDictionary { ["Subtype"] = new CosName("Type1"), ["BaseFont"] = new CosName("Helvetica") };
            for (var i = 0; i < 50_000; i++)
            {
                next = write(null, new CosDictionary
                {
                    ["Subtype"] = new CosName("Type3"),
                    ["Resources"] = new CosDictionary { ["Font"] = new CosDictionary { ["F"] = next } },
                });
            }

            var page = InvoicePdfs.Without(document.Pages[1].Dictionary);
            page["Resources"] = new CosDictionary { ["Font"] = new CosDictionary { ["F"] = next } };
            write(document.Pages[1].Reference, page);
        });

        Assert.Equal("SPDF-PDFA-005", Assert.Single(PdfOperations.CheckPdfA3b(pdf)).Code);
    }

    [Fact]
    [Spec("DOC-005/R1")]
    [Spec("DOC-005/R2")]
    [Spec("DOC-005/R3")]
    public void DamagedInput_GivesDiagnosticsNotExceptions()
    {
        var source = InvoicePdfs.Plain();
        var xml = InvoicePdfs.Xml();
        var random = new Random(7);
        for (var i = 0; i < 400; i++)
        {
            var damaged = source.ToArray();
            for (var change = 0; change < 1 + (i % 8); change++)
            {
                damaged[random.Next(damaged.Length)] = (byte)" 0123456789/<>[]()R"[random.Next(19)];
            }

            _ = PdfOperations.AttachFacturX(damaged, xml);
            _ = PdfOperations.ReadFacturX(damaged);
            _ = PdfOperations.CheckPdfA3b(damaged);
        }
    }

    [Fact]
    [Spec("DOC-005/R3")]
    public void Check_ReportsAnEncryptedFileAndAnUnreadableOne()
    {
        var encrypted = Pdf.Render(
            new SmartPdf.Core.Model.PdfDocument
            {
                Title = "Secret",
                Language = "en",
                Sections = [new Section { Content = [new Paragraph("Secret")] }],
            },
            new RenderOptions
            {
                Encryption = new PdfEncryption
                {
                    Seed = Enumerable.Repeat((byte)7, 32).ToArray(),
                    UserPassword = "user",
                    OwnerPassword = "owner",
                },
            });

        Assert.Equal("SPDF-PDFA-001", Assert.Single(PdfOperations.CheckPdfA3b(encrypted.Pdf)).Code);
        Assert.Equal("SPDF-OPS-001", Assert.Single(PdfOperations.CheckPdfA3b("not a PDF"u8.ToArray())).Code);
    }
}
