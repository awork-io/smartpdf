using System.Text;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.EInvoice;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.EInvoicing;
using Xunit;

namespace SmartPdf.Tests.Operations;

/// <summary>Invoice PDFs as a billing system delivers them, and ways to change single objects of a PDF.</summary>
internal static class InvoicePdfs
{
    /// <summary>A valid EN 16931 invoice.</summary>
    internal static byte[] Xml()
    {
        var result = CiiXmlWriter.Write(EInvoiceSamples.Create());
        Assert.True(result.Succeeded);
        return result.Xml.ToArray();
    }

    /// <summary>
    /// Two pages that are not PDF/A: a link without the Print flag, no XMP metadata, no output intent, and title and
    /// author only in <c>/Info</c>.
    /// </summary>
    internal static byte[] Plain()
    {
        var rendered = Pdf.Render(new SmartPdf.Core.Model.PdfDocument
        {
            Title = "Invoice",
            Language = "en",
            Sections =
            [
                new Section
                {
                    Content =
                    [
                        new Heading(1, "Invoice RE-2026-7"),
                        new Paragraph(
                        [
                            new TextRun("Pay online at "),
                            new SmartPdf.Core.Model.Link([new TextRun("our portal")]) { Uri = "https://billing.example.com/RE-2026-7" },
                        ]),
                        new PageBreak(),
                        new Paragraph("Terms: 30 days net."),
                    ],
                },
            ],
        });
        Assert.True(rendered.Succeeded);
        var document = TestPdf.Open(rendered.Pdf.ToArray());
        var writer = CosWriter.CreateIncrementalUpdate(rendered.Revision!);

        var links = 0;
        foreach (var page in document.Pages)
        {
            foreach (var reference in Annotations(document, page).Cast<CosIndirectReference>())
            {
                writer.WriteObject(reference, Without((CosDictionary)document.GetObject(reference), "F"));
                links++;
            }
        }

        Assert.True(links > 0, "The fixture has no link.");
        writer.WriteObject((CosIndirectReference)document.Trailer["Root"], Without(document.Root, "Metadata"));
        var info = writer.WriteObject(new CosDictionary
        {
            ["Title"] = CosString.FromText("Invoice RE-2026-7 – Müller & <Söhne>"),
            ["Author"] = CosString.FromText("Example Seller GmbH"),
            ["Subject"] = CosString.FromText("Subscription"),
            ["Producer"] = CosString.FromText("Billing Engine 1.0"),
            ["CreationDate"] = new CosString(Encoding.ASCII.GetBytes("D:20261201093000+01'00'")),
        });
        return writer.Finish(new CosDictionary { ["Info"] = info }).Bytes.ToArray();
    }

    /// <summary>Adds a font that is not embedded to the resources of the second page.</summary>
    internal static byte[] WithUnembeddedFont(byte[] pdf) => ChangedPage(pdf, 1, static (document, page) =>
    {
        var resources = Without((CosDictionary)document.Resolve(page["Resources"]));
        var fonts = Without((CosDictionary)document.Resolve(resources["Font"]));
        fonts["Helv"] = new CosDictionary
        {
            ["Type"] = new CosName("Font"),
            ["Subtype"] = new CosName("Type1"),
            ["BaseFont"] = new CosName("Helvetica"),
        };
        resources["Font"] = fonts;
        page["Resources"] = resources;
    });

    /// <summary>
    /// <paramref name="pdf"/> with an incremental update. <paramref name="change"/> gets the document and a way to
    /// replace an object or to add one.
    /// </summary>
    internal static byte[] Changed(ReadOnlyMemory<byte> pdf, Action<CosDocument, Func<CosIndirectReference?, CosObject, CosIndirectReference>> change)
    {
        var document = TestPdf.Open(pdf.ToArray());
        var size = (int)((CosInteger)document.Trailer["Size"]).Value;
        var objects = new List<(CosIndirectReference Reference, CosObject Value)>();
        change(document, (reference, value) =>
        {
            var target = reference ?? new CosIndirectReference(size++);
            objects.Add((target, value));
            return target;
        });

        var output = new MemoryStream();
        output.Write(pdf.Span);
        var offsets = new List<(CosIndirectReference Reference, long Offset)>();
        foreach (var (reference, value) in objects)
        {
            offsets.Add((reference, output.Position));
            output.Write(Encoding.ASCII.GetBytes($"{reference.ObjectNumber} {reference.Generation} obj\n"));
            output.Write(Serialized(value));
            output.Write("\nendobj\n"u8);
        }

        var text = CosText.Latin1(pdf);
        var previous = long.Parse(
            text[(text.LastIndexOf("startxref", StringComparison.Ordinal) + 9)..].Split('%')[0].Trim(),
            System.Globalization.CultureInfo.InvariantCulture);
        var table = output.Position;
        var xref = new StringBuilder("xref\n");
        foreach (var (reference, offset) in offsets)
        {
            xref.Append(System.Globalization.CultureInfo.InvariantCulture, $"{reference.ObjectNumber} 1\n{offset:D10} {reference.Generation:D5} n\r\n");
        }

        output.Write(Encoding.ASCII.GetBytes(xref.ToString()));
        var trailer = new CosDictionary();
        foreach (var (key, value) in document.Trailer)
        {
            trailer[key] = value;
        }

        trailer["Size"] = new CosInteger(size);
        trailer["Prev"] = new CosInteger(previous);
        output.Write("trailer\n"u8);
        output.Write(Serialized(trailer));
        output.Write(Encoding.ASCII.GetBytes($"\nstartxref\n{table}\n%%EOF\n"));
        return output.ToArray();
    }

    /// <summary>Changes the catalog.</summary>
    internal static byte[] ChangedCatalog(ReadOnlyMemory<byte> pdf, Action<CosDictionary> change) => Changed(pdf, (document, write) =>
    {
        var root = Without(document.Root);
        change(root);
        write((CosIndirectReference)document.Trailer["Root"], root);
    });

    /// <summary>Changes the dictionary of a page.</summary>
    internal static byte[] ChangedPage(ReadOnlyMemory<byte> pdf, int page, Action<CosDocument, CosDictionary> change) => Changed(pdf, (document, write) =>
    {
        var dictionary = Without(document.Pages[page].Dictionary);
        change(document, dictionary);
        write(document.Pages[page].Reference, dictionary);
    });

    /// <summary>A copy of a dictionary without some keys.</summary>
    internal static CosDictionary Without(CosDictionary dictionary, params string[] keys)
    {
        var copy = new CosDictionary();
        foreach (var (key, value) in dictionary)
        {
            if (!keys.Contains(key.ToString()))
            {
                copy[key] = value;
            }
        }

        return copy;
    }

    internal static IEnumerable<CosObject> Annotations(CosDocument document, CosPage page) =>
        page.Dictionary.TryGetValue("Annots", out var value) ? (CosArray)document.Resolve(value) : [];

    // The writer serializes a value inside a file of its own; this takes it out again.
    private static byte[] Serialized(CosObject value)
    {
        var writer = new CosWriter();
        var reference = writer.WriteObject(value);
        var bytes = writer.Finish(new CosDictionary { ["Root"] = reference }).Bytes.Span;
        var start = bytes.IndexOf("1 0 obj\n"u8) + 8;
        var end = bytes.LastIndexOf("\nendobj"u8);
        return bytes[start..end].ToArray();
    }
}
