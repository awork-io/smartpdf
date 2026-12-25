using System.Text;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Signatures;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Signatures;
using Xunit;
using static SmartPdf.Tests.Operations.OperationDocuments;

namespace SmartPdf.Tests.Operations;

public sealed class MergeTests
{
    private static PdfEncryption Encryption() =>
        new() { Seed = Enumerable.Repeat((byte)7, 32).ToArray(), UserPassword = "user", OwnerPassword = "owner" };

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_AppendsAllPagesInOrder()
    {
        var result = PdfOperations.Merge([Pages("Alpha one", "Alpha two"), Pages("Beta one", "Beta two")]);

        var pdf = Succeeded(result);

        // SmartPdf always writes tags, which a merge leaves behind.
        Assert.Equal(["SPDF-OPS-004 /pdfs/0", "SPDF-OPS-004 /pdfs/1"], result.Diagnostics.Select(static d => $"{d.Code} {d.Path}"));
        Assert.Equal(["Alpha one", "Alpha two", "Beta one", "Beta two"], Texts(pdf));
        Assert.StartsWith("%PDF-1.7\n", CosText.Latin1(pdf), StringComparison.Ordinal);
        Assert.Equal(new CosName("Pages"), Dictionary(Open(pdf), Open(pdf).Root, "Pages")["Type"]);
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_WritesPdf20IfAnySourceIsPdf20()
    {
        var modern = Pdf.Render(new PdfDocument
        {
            Title = "Modern",
            Language = "en",
            Conformance = [SmartPdf.Core.Conformance.ConformanceProfile.PdfA4],
            Sections = [new Section { Content = [new Paragraph("Modern")] }],
        });

        var pdf = Succeeded(PdfOperations.Merge([Pages("Old"), modern.Pdf]));

        Assert.StartsWith("%PDF-2.0\n", CosText.Latin1(pdf), StringComparison.Ordinal);
        Assert.Equal(["Old", "Modern"], Texts(pdf));
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_AppliesInheritedAttributesToEveryPage()
    {
        var result = PdfOperations.Merge([HandWrittenPdfs.InheritedAttributes()]);

        var pdf = Succeeded(result);
        Assert.Empty(result.Diagnostics);
        var document = Open(pdf);
        Assert.Equal([90, 0], document.Pages.Select(static p => p.Rotate));
        foreach (var page in document.Pages)
        {
            Assert.True(page.Dictionary.ContainsKey("MediaBox"));
            Assert.True(page.Dictionary.ContainsKey("CropBox"));
            Assert.True(page.Dictionary.ContainsKey("Resources"));
            Assert.Equal(new CosRectangle(0, 0, 300, 400), page.MediaBox);
            Assert.Equal(new CosRectangle(10, 20, 290, 380), page.CropBox);
            Assert.True(page.Resources.ContainsKey("ExtGState"));
            Assert.Equal("10 10 m 50 50 l S", PageContent(document, 0));
        }

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(CosText.Latin1(pdf), "/Type /Pages"));
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_KeepsLinksAndPointsThemAtTheCopiedPages()
    {
        var linked = Render(
            new Paragraph([
                new Link("web") { Uri = "https://example.com/" },
                new Link("forward") { TargetId = "end" },
            ]),
            new Paragraph("The end") { Id = "end" });

        var pdf = Succeeded(PdfOperations.Merge([Pages("First", "Second"), linked.Pdf]));

        var document = Open(pdf);
        var links = Annotations(document, 2);
        Assert.Equal(2, links.Length);
        Assert.Equal("https://example.com/", DecodeText(Assert.IsType<CosString>(Dictionary(document, links[0], "A")["URI"])));
        Assert.Equal(3, TargetPage(document, Dictionary(document, links[1], "A")["D"]));
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_ResolvesNamedDestinations()
    {
        var result = PdfOperations.Merge([Pages("Cover"), HandWrittenPdfs.NamedDestinations()]);

        var document = Open(Succeeded(result));
        var links = Annotations(document, 1);
        Assert.Equal(3, TargetPage(document, links[0]["Dest"]));
        Assert.Equal(2, TargetPage(document, Dictionary(document, links[1], "A")["D"]));
        Assert.Equal("One@2(Two@3),Three@4-(Web)", Outlines(document));
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_ConcatenatesTheBookmarksOfAllSources()
    {
        var first = Render(new Heading(1, "Invoice"), new Heading(1, "Terms"));
        var second = Render(new Column([new Heading(1, "Report"), new Heading(2, "Summary")]));

        var pdf = Succeeded(PdfOperations.Merge([first.Pdf, second.Pdf]));

        var document = Open(pdf);
        Assert.Equal("Invoice@1,Terms@2,Report@3(Summary@3)", Outlines(document));
        Assert.Equal(4, Assert.IsType<CosInteger>(Dictionary(document, document.Root, "Outlines")["Count"]).Value);
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_FlattensFormFieldsSoThatTheirValuesStayVisible()
    {
        var form = Render(new Column([
            new TextField("name") { Label = "Name", Value = "Grace Hopper" },
            new CheckBox("agree") { Label = "Agree", Checked = true },
        ]));

        var result = PdfOperations.Merge([form.Pdf]);

        var pdf = Succeeded(result);
        var warning = Assert.Single(result.Diagnostics, static d => d.Code == "SPDF-OPS-005");
        Assert.Equal((DiagnosticSeverity.Warning, "/pdfs/0"), (warning.Severity, warning.Path));
        var document = Open(pdf);
        Assert.Empty(Annotations(document, 0));
        Assert.False(document.Root.ContainsKey("AcroForm"));
        Assert.Contains("Grace Hopper", Texts(pdf)[0], StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_WarnsAboutWhatItDoesNotCarryOver()
    {
        var tagged = Pdf.Render(new PdfDocument
        {
            Title = "Tagged",
            Language = "en",
            Conformance = [SmartPdf.Core.Conformance.ConformanceProfile.PdfA3b, SmartPdf.Core.Conformance.ConformanceProfile.PdfUA1],
            Resources = [new("data", ResourceSource.Inline(Encoding.ASCII.GetBytes("a,b")))],
            Attachments =
            [
                new Attachment("data") { Name = "data.csv", MimeType = "text/csv", Relationship = AttachmentRelationship.Data },
            ],
            Sections = [new Section { Content = [new Heading(1, "Tagged")] }],
        });

        var result = PdfOperations.Merge([HandWrittenPdfs.Page(string.Empty), tagged.Pdf]);

        Succeeded(result);
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-OPS-004", "/pdfs/1"), (warning.Code, warning.Path));
        Assert.Contains("tags", warning.Message, StringComparison.Ordinal);
        Assert.Contains("attachments", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_WarnsThatSignaturesBecomeInvalid()
    {
        var signed = PdfSigner.Sign(Render(new Paragraph("Signed")).Revision!, TestCertificates.Rsa, new SignatureOptions
        {
            SigningTime = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero),
        });

        var result = PdfOperations.Merge([signed.Bytes]);

        Succeeded(result);
        Assert.Contains(result.Diagnostics, static d => d.Code == "SPDF-OPS-007");
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_ReportsInputItCannotUseAndWritesNothing()
    {
        var encrypted = Pdf.Render(
            new PdfDocument { Title = "Secret", Language = "en", Sections = [new Section()] },
            new RenderOptions { Encryption = Encryption() });
        var empty = new TestPdf();
        empty.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        empty.Add(2, "<< /Type /Pages /Kids [] /Count 0 >>");
        empty.FinishTable();

        var result = PdfOperations.Merge(
            [Pages("Good"), ReadOnlyMemory<byte>.Empty, CosText.Bytes("not a PDF"), encrypted.Pdf, empty.ToArray()]);

        Assert.False(result.Succeeded);
        Assert.True(result.Pdf.IsEmpty);
        Assert.Null(result.Revision);
        Assert.Equal(
            ["SPDF-OPS-001 /pdfs/1", "SPDF-OPS-001 /pdfs/2", "SPDF-OPS-001 /pdfs/3", "SPDF-OPS-002 /pdfs/4"],
            result.Diagnostics.Select(static d => $"{d.Code} {d.Path}"));
        Assert.Contains("Encrypted", result.Diagnostics[2].Message, StringComparison.Ordinal);
        Assert.Throws<PdfRenderException>(() => result.Save(Path.Combine(Path.GetTempPath(), "smartpdf-never.pdf")));
        Assert.Throws<PdfRenderException>(() => result.WriteTo(Stream.Null));
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_ReportsAnEmptyList()
    {
        var result = PdfOperations.Merge([]);

        Assert.Equal("SPDF-OPS-002", Assert.Single(result.Diagnostics).Code);
        Assert.True(result.Pdf.IsEmpty);
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_DoesNotThrowOnDamagedInput()
    {
        var sources = new[] { HandWrittenPdfs.NamedDestinations(), HandWrittenPdfs.InheritedAttributes() };
        byte[] replacements = [(byte)' ', (byte)'0', (byte)'9', (byte)'R', (byte)'/', (byte)'<', (byte)']', 0xFF];
        foreach (var source in sources)
        {
            for (var at = 0; at < source.Length; at += 3)
            {
                var damaged = source.ToArray();
                damaged[at] = replacements[at % replacements.Length];

                var result = PdfOperations.Merge([damaged]);

                if (result.Succeeded)
                {
                    Assert.NotEmpty(Open(result.Pdf).Pages);
                }
            }
        }
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_ReportsAnObjectItCannotRead()
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        pdf.Add(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 9 9] /Resources << /Font << /F 4 0 R >> >> >>");
        pdf.Add(4, "<< /Broken");
        pdf.FinishTable();

        var result = PdfOperations.Merge([pdf.ToArray()]);

        Assert.False(result.Succeeded);
        Assert.False(result.Pdf.IsEmpty);
        Assert.Equal("SPDF-OPS-008", Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_CopiesLongReferenceChains()
    {
        var pdf = Succeeded(PdfOperations.Merge([HandWrittenPdfs.ReferenceChain(20_000)]));

        Assert.Contains("/Last true", CosText.Latin1(pdf), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_EndsOnADestinationThatContainsItself()
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R /Dests << /a [3 0 R << /S /GoTo /D /a >>] >> >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 9 9] >>");
        pdf.Add(3, "<< /Type /Page /Parent 2 0 R /Annots [<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /Dest /a >>] >>");
        pdf.FinishTable();

        var document = Open(Succeeded(PdfOperations.Merge([pdf.ToArray()])));

        Assert.Equal(0, TargetPage(document, Annotations(document, 0)[0]["Dest"]));
    }

    [Fact]
    [Spec("DOC-004/R1")]
    public void Merge_IsDeterministic()
    {
        var sources = new[] { Pages("A", "B"), HandWrittenPdfs.NamedDestinations() };

        Assert.Equal(PdfOperations.Merge(sources).Pdf.ToArray(), PdfOperations.Merge(sources).Pdf.ToArray());
    }
}
