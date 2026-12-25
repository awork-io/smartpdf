using System.Security.Cryptography;
using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.EInvoice;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.EInvoicing;
using Xunit;
using static SmartPdf.Tests.Operations.OperationDocuments;

namespace SmartPdf.Tests.Operations;

public sealed class FacturXTests
{
    private const int Print = 4;

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_EmbedsTheXmlAsAnAssociatedFile()
    {
        var xml = InvoicePdfs.Xml();

        var pdf = Succeeded(PdfOperations.AttachFacturX(InvoicePdfs.Plain(), xml));

        var document = Open(pdf);
        var specification = Assert.IsType<CosDictionary>(document.Resolve(Assert.Single(Array(document, document.Root, "AF"))));
        Assert.Equal("factur-x.xml", DecodeText(Assert.IsType<CosString>(specification["F"])));
        Assert.Equal("factur-x.xml", DecodeText(Assert.IsType<CosString>(specification["UF"])));
        Assert.Equal(new CosName("Alternative"), specification["AFRelationship"]);
        var file = Assert.IsType<CosStream>(document.Resolve(Dictionary(document, specification, "EF")["F"]));
        Assert.Equal(new CosName("text/xml"), file.Dictionary["Subtype"]);
        var parameters = Dictionary(document, file.Dictionary, "Params");
        Assert.Equal(xml.Length, Assert.IsType<CosInteger>(parameters["Size"]).Value);
#pragma warning disable CA5351 // The test compares the checksum of PDF with the platform; it protects nothing.
        Assert.Equal(MD5.HashData(xml), Assert.IsType<CosString>(parameters["CheckSum"]).Bytes.ToArray());
#pragma warning restore CA5351
        Assert.True(document.TryDecodeStream(file, out var data, out _));
        Assert.Equal(xml, data.ToArray());
        var names = Array(document, Dictionary(document, Dictionary(document, document.Root, "Names"), "EmbeddedFiles"), "Names");
        Assert.Equal(2, names.Count);
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_WritesWhatPdfA3bAsksOfTheContainer()
    {
        var result = PdfOperations.AttachFacturX(InvoicePdfs.Plain(), InvoicePdfs.Xml());

        var pdf = Succeeded(result);
        Assert.Empty(result.Diagnostics);
        Assert.StartsWith("%PDF-1.7\n", CosText.Latin1(pdf), StringComparison.Ordinal);
        var document = Open(pdf);
        var metadata = Assert.IsType<CosStream>(document.Resolve(document.Root["Metadata"]));
        Assert.False(metadata.Dictionary.ContainsKey("Filter"));
        var xmp = Encoding.UTF8.GetString(metadata.Data.Span);
        Assert.Contains("<pdfaid:part>3</pdfaid:part>", xmp, StringComparison.Ordinal);
        Assert.Contains("<pdfaid:conformance>B</pdfaid:conformance>", xmp, StringComparison.Ordinal);
        Assert.Contains("<fx:ConformanceLevel>EN 16931</fx:ConformanceLevel>", xmp, StringComparison.Ordinal);
        Assert.Contains("<fx:DocumentFileName>factur-x.xml</fx:DocumentFileName>", xmp, StringComparison.Ordinal);
        Assert.Contains("<fx:Version>1.0</fx:Version>", xmp, StringComparison.Ordinal);
        Assert.Contains("<fx:DocumentType>INVOICE</fx:DocumentType>", xmp, StringComparison.Ordinal);
        Assert.Contains("<pdfaSchema:prefix>fx</pdfaSchema:prefix>", xmp, StringComparison.Ordinal);
        var intent = Assert.IsType<CosDictionary>(document.Resolve(Assert.Single(Array(document, document.Root, "OutputIntents"))));
        Assert.Equal(new CosName("GTS_PDFA1"), intent["S"]);
        Assert.Equal(2, Assert.IsType<CosArray>(document.Trailer["ID"]).Count);
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_KeepsPagesTextAndMetadata()
    {
        var source = InvoicePdfs.Plain();

        var pdf = Succeeded(PdfOperations.AttachFacturX(source, InvoicePdfs.Xml()));

        Assert.Equal(Texts(source), Texts(pdf));
        var (before, after) = (Open(source), Open(pdf));
        Assert.Equal(before.Pages.Count, after.Pages.Count);
        for (var i = 0; i < before.Pages.Count; i++)
        {
            Assert.Equal(PageContent(before, i), PageContent(after, i));
            Assert.Equal(before.Pages[i].MediaBox, after.Pages[i].MediaBox);
        }

        Assert.Equal(Outlines(before), Outlines(after));
        Assert.NotEmpty(Outlines(after));
        var xmp = Encoding.UTF8.GetString(Assert.IsType<CosStream>(after.Resolve(after.Root["Metadata"])).Data.Span);
        Assert.Contains("Invoice RE-2026-7 – Müller &amp; &lt;Söhne&gt;", xmp, StringComparison.Ordinal);
        Assert.Contains("Example Seller GmbH", xmp, StringComparison.Ordinal);
        Assert.Contains("Subscription", xmp, StringComparison.Ordinal);
        Assert.Contains("<pdf:Producer>Billing Engine 1.0</pdf:Producer>", xmp, StringComparison.Ordinal);
        Assert.Contains("<xmp:CreateDate>2026-12-01T09:30:00+01:00</xmp:CreateDate>", xmp, StringComparison.Ordinal);
        var info = Assert.IsType<CosDictionary>(after.Resolve(after.Trailer["Info"]));
        Assert.Equal("Example Seller GmbH", DecodeText(Assert.IsType<CosString>(info["Author"])));
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_SetsThePrintFlagOfLinks()
    {
        var source = InvoicePdfs.Plain();
        Assert.All(Annotations(Open(source), 0), static link => Assert.False(link.ContainsKey("F")));

        var pdf = Succeeded(PdfOperations.AttachFacturX(source, InvoicePdfs.Xml()));

        Assert.All(Annotations(Open(pdf), 0), static link => Assert.Equal(Print, Assert.IsType<CosInteger>(link["F"]).Value));
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_SetsThePrintFlagOfADirectLinkAndKeepsOtherFlags()
    {
        var source = InvoicePdfs.ChangedPage(InvoicePdfs.Plain(), 0, static (document, page) =>
        {
            var link = InvoicePdfs.Without((CosDictionary)document.Resolve(Assert.Single((CosArray)document.Resolve(page["Annots"]))), "StructParent");
            link["F"] = new CosInteger(8);
            page["Annots"] = new CosArray([link]);
        });

        var pdf = Succeeded(PdfOperations.AttachFacturX(source, InvoicePdfs.Xml()));

        Assert.Equal(12, Assert.IsType<CosInteger>(Assert.Single(Annotations(Open(pdf), 0))["F"]).Value);
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_FailsWhenLinksAreLeftWithoutThePrintFlag()
    {
        var result = PdfOperations.AttachFacturX(
            InvoicePdfs.Plain(), InvoicePdfs.Xml(), options: new AttachFacturXOptions { FixLinkAnnotationPrintFlags = false });

        Assert.False(result.Succeeded);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-PDFA-006", "/pdf/pages/0/annotations/0"), (diagnostic.Code, diagnostic.Path));
        Assert.Throws<PdfRenderException>(() => result.WriteTo(Stream.Null));
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_RunsThePdfACheckUnlessTurnedOff()
    {
        var source = InvoicePdfs.WithUnembeddedFont(InvoicePdfs.Plain());

        var checkedResult = PdfOperations.AttachFacturX(source, InvoicePdfs.Xml());
        var uncheckedResult = PdfOperations.AttachFacturX(
            source, InvoicePdfs.Xml(), options: new AttachFacturXOptions { ValidatePdfA3b = false });

        Assert.False(checkedResult.Succeeded);
        Assert.Equal("SPDF-PDFA-005", Assert.Single(checkedResult.Diagnostics).Code);
        Assert.False(checkedResult.Pdf.IsEmpty);
        Assert.True(uncheckedResult.Succeeded);
        Assert.Empty(uncheckedResult.Diagnostics);
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_GivesTheSameBytesForTheSameInput()
    {
        var (source, xml) = (InvoicePdfs.Plain(), InvoicePdfs.Xml());

        var first = Succeeded(PdfOperations.AttachFacturX(source, xml));
        var second = Succeeded(PdfOperations.AttachFacturX(source, xml));

        Assert.True(first.Span.SequenceEqual(second.Span));
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_ReplacesAnEarlierInvoiceAndKeepsOtherFiles()
    {
        var rendered = Pdf.Render(new SmartPdf.Core.Model.PdfDocument
        {
            Title = "Hybrid",
            Language = "en",
            Conformance = [ConformanceProfile.PdfA3b],
            Attachments =
            [
                new Attachment("terms")
                {
                    Name = "terms.txt",
                    MimeType = "text/plain",
                    Relationship = AttachmentRelationship.Supplement,
                },
            ],
            Resources = ResourceMap.Create([new("terms", new InlineResource("30 days net."u8.ToArray()))]),
            Sections = [new Section { Content = [new Paragraph("Invoice")] }],
        });
        Assert.True(rendered.Succeeded);
        var first = Succeeded(PdfOperations.AttachFacturX(
            rendered.Pdf, "<old/>"u8.ToArray(), FacturXConformanceLevel.XRechnung));
        var xml = InvoicePdfs.Xml();

        var pdf = Succeeded(PdfOperations.AttachFacturX(first, xml));

        var document = Open(pdf);
        var files = Array(document, document.Root, "AF")
            .Select(item => DecodeText(Assert.IsType<CosString>(Assert.IsType<CosDictionary>(document.Resolve(item))["UF"])));
        Assert.Equal(["terms.txt", "factur-x.xml"], files);
        var names = Array(document, Dictionary(document, Dictionary(document, document.Root, "Names"), "EmbeddedFiles"), "Names");
        Assert.Equal(["factur-x.xml", "terms.txt"], names.OfType<CosString>().Select(DecodeText));
        Assert.DoesNotContain("<old/>", CosText.Latin1(pdf), StringComparison.Ordinal);
        Assert.Equal(xml, PdfOperations.ReadFacturX(pdf).Xml.ToArray());
    }

    [Theory]
    [InlineData(FacturXConformanceLevel.Minimum, "factur-x.xml", "MINIMUM", "1.0", "Data")]
    [InlineData(FacturXConformanceLevel.BasicWL, "factur-x.xml", "BASIC WL", "1.0", "Data")]
    [InlineData(FacturXConformanceLevel.Basic, "factur-x.xml", "BASIC", "1.0", "Alternative")]
    [InlineData(FacturXConformanceLevel.EN16931, "factur-x.xml", "EN 16931", "1.0", "Alternative")]
    [InlineData(FacturXConformanceLevel.Extended, "factur-x.xml", "EXTENDED", "1.0", "Alternative")]
    [InlineData(FacturXConformanceLevel.XRechnung, "xrechnung.xml", "XRECHNUNG", "3.0", "Alternative")]
    [Spec("DOC-005/R1")]
    [Spec("DOC-005/R2")]
    public void EveryLevel_HasItsDefaultsAndIsReadBack(
        FacturXConformanceLevel level, string fileName, string name, string version, string relationship)
    {
        var xml = InvoicePdfs.Xml();

        var pdf = Succeeded(PdfOperations.AttachFacturX(InvoicePdfs.Plain(), xml, level));
        var read = PdfOperations.ReadFacturX(pdf);

        var text = CosText.Latin1(pdf);
        Assert.Contains($"<fx:ConformanceLevel>{name}</fx:ConformanceLevel>", text, StringComparison.Ordinal);
        Assert.Contains($"<fx:Version>{version}</fx:Version>", text, StringComparison.Ordinal);
        Assert.Contains($"/AFRelationship /{relationship}", text, StringComparison.Ordinal);
        Assert.True(read.Succeeded);
        Assert.Empty(read.Diagnostics);
        Assert.Equal((level, fileName), (read.Profile, read.FileName));
        Assert.Equal(xml, read.Xml.ToArray());
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_UsesTheOptions()
    {
        var options = new AttachFacturXOptions { DocumentFileName = "invoice.xml", Version = "2.3", DocumentType = "CREDIT" };

        var pdf = Succeeded(PdfOperations.AttachFacturX(InvoicePdfs.Plain(), InvoicePdfs.Xml(), options: options));

        var text = CosText.Latin1(pdf);
        Assert.Contains("<fx:DocumentFileName>invoice.xml</fx:DocumentFileName>", text, StringComparison.Ordinal);
        Assert.Contains("<fx:Version>2.3</fx:Version>", text, StringComparison.Ordinal);
        Assert.Contains("<fx:DocumentType>CREDIT</fx:DocumentType>", text, StringComparison.Ordinal);
        Assert.Equal("invoice.xml", PdfOperations.ReadFacturX(pdf).FileName);
    }

    [Fact]
    [Spec("DOC-005/R1")]
    public void Attach_ReportsUnusableInputWithoutAPdf()
    {
        var (source, xml) = (InvoicePdfs.Plain(), InvoicePdfs.Xml());
        var cases = new (OperationResult Result, string Code)[]
        {
            (PdfOperations.AttachFacturX("not a PDF"u8.ToArray(), xml), "SPDF-OPS-001"),
            (PdfOperations.AttachFacturX(Encrypted(), xml), "SPDF-OPS-001"),
            (PdfOperations.AttachFacturX(source, ReadOnlyMemory<byte>.Empty), "SPDF-FX-007"),
            (PdfOperations.AttachFacturX(source, xml, (FacturXConformanceLevel)99), "SPDF-FX-003"),
            (PdfOperations.AttachFacturX(source, xml, options: new AttachFacturXOptions { Version = " " }), "SPDF-FX-003"),
            (PdfOperations.AttachFacturX(source, xml, options: new AttachFacturXOptions { DocumentFileName = "a/b.xml" }), "SPDF-ATT-001"),
        };

        foreach (var (result, code) in cases)
        {
            Assert.False(result.Succeeded);
            Assert.True(result.Pdf.IsEmpty);
            Assert.Null(result.Revision);
            Assert.Equal(code, Assert.Single(result.Diagnostics).Code);
        }
    }

    [Fact]
    [Spec("DOC-005/R2")]
    public void Read_ReadsAnInvoiceThatSmartPdfRendered()
    {
        var rendered = Pdf.Render(new SmartPdf.Core.Model.PdfDocument
        {
            Title = "Invoice",
            Language = "en",
            Sections = [new Section { Content = [new Paragraph("Invoice")] }],
        }.WithEInvoice(EInvoiceSamples.Create()));

        var read = PdfOperations.ReadFacturX(rendered.Pdf);

        Assert.True(read.Succeeded);
        Assert.Equal((FacturXConformanceLevel.EN16931, "factur-x.xml"), (read.Profile, read.FileName));
        Assert.Equal(InvoicePdfs.Xml(), read.Xml.ToArray());
    }

    [Fact]
    [Spec("DOC-005/R2")]
    public void Read_WorksWithoutAssociatedFilesAndWithANameTreeOfKids()
    {
        var attached = Succeeded(PdfOperations.AttachFacturX(InvoicePdfs.Plain(), InvoicePdfs.Xml()));
        var pdf = InvoicePdfs.Changed(attached, static (document, write) =>
        {
            var tree = Dictionary(document, Dictionary(document, document.Root, "Names"), "EmbeddedFiles");
            var leaf = write(null, InvoicePdfs.Without(tree));
            var root = InvoicePdfs.Without(document.Root, "AF");
            root["Names"] = new CosDictionary { ["EmbeddedFiles"] = new CosDictionary { ["Kids"] = new CosArray([leaf]) } };
            write((CosIndirectReference)document.Trailer["Root"], root);
        });

        var read = PdfOperations.ReadFacturX(pdf);

        Assert.True(read.Succeeded);
        Assert.Equal(InvoicePdfs.Xml(), read.Xml.ToArray());
    }

    [Fact]
    [Spec("DOC-005/R2")]
    public void Read_ReportsWhatIsMissing()
    {
        var attached = Succeeded(PdfOperations.AttachFacturX(InvoicePdfs.Plain(), InvoicePdfs.Xml()));
        var cases = new (ReadOnlyMemory<byte> Pdf, string Code)[]
        {
            ("not a PDF"u8.ToArray(), "SPDF-OPS-001"),
            (InvoicePdfs.Plain(), "SPDF-FX-004"),
            (Pages("No invoice"), "SPDF-FX-004"),
            (InvoicePdfs.ChangedCatalog(attached, static root => root.Remove("Metadata")), "SPDF-FX-004"),
            (InvoicePdfs.ChangedCatalog(attached, static root =>
            {
                root.Remove("AF");
                root.Remove("Names");
            }), "SPDF-FX-005"),
        };

        foreach (var (pdf, code) in cases)
        {
            var read = PdfOperations.ReadFacturX(pdf);

            Assert.False(read.Succeeded);
            Assert.True(read.Xml.IsEmpty);
            // What the metadata declares is reported even when the XML is gone.
            Assert.Equal(code == "SPDF-FX-005" ? FacturXConformanceLevel.EN16931 : null, read.Profile);
            Assert.Equal(code, Assert.Single(read.Diagnostics).Code);
        }
    }

    [Fact]
    [Spec("DOC-005/R2")]
    public void Read_WarnsAboutAnUnknownLevel()
    {
        var attached = Succeeded(PdfOperations.AttachFacturX(InvoicePdfs.Plain(), InvoicePdfs.Xml()));
        var pdf = InvoicePdfs.Changed(attached, static (document, write) =>
        {
            var reference = (CosIndirectReference)document.Root["Metadata"];
            var xmp = Encoding.UTF8.GetString(((CosStream)document.GetObject(reference)).Data.Span)
                .Replace(">EN 16931<", ">COMFORT<", StringComparison.Ordinal);
            var bytes = Encoding.UTF8.GetBytes(xmp);
            var stream = new CosStream(bytes);
            stream.Dictionary["Type"] = new CosName("Metadata");
            stream.Dictionary["Subtype"] = new CosName("XML");
            write(reference, stream);
        });

        var read = PdfOperations.ReadFacturX(pdf);

        Assert.True(read.Succeeded);
        Assert.Null(read.Profile);
        Assert.Equal(InvoicePdfs.Xml(), read.Xml.ToArray());
        var warning = Assert.Single(read.Diagnostics);
        Assert.Equal(("SPDF-FX-003", DiagnosticSeverity.Warning), (warning.Code, warning.Severity));
    }

    private static byte[] Encrypted() => Pdf.Render(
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
        }).Pdf.ToArray();

    private static CosDictionary[] Annotations(CosDocument document, int page) => OperationDocuments.Annotations(document, page);
}
