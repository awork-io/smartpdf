using System.Text;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using static SmartPdf.Tests.Operations.OperationDocuments;

namespace SmartPdf.Tests.Operations;

/// <summary>A PDF/A-3b invoice, and copies of it that each break one rule.</summary>
internal static class PdfA3bCases
{
    internal static byte[] Compliant() => Succeeded(PdfOperations.AttachFacturX(InvoicePdfs.Plain(), InvoicePdfs.Xml())).ToArray();

    internal static IEnumerable<(string Name, byte[] Pdf, string Code, string Path)> Broken()
    {
        var pdf = Compliant();
        yield return ("unembedded font", InvoicePdfs.WithUnembeddedFont(pdf), "SPDF-PDFA-005", "/pdf/pages/1/resources/font/Helv");
        yield return ("no metadata", InvoicePdfs.ChangedCatalog(pdf, static root => root.Remove("Metadata")), "SPDF-PDFA-003", "/pdf/catalog/metadata");
        yield return ("no output intent", InvoicePdfs.ChangedCatalog(pdf, static root => root.Remove("OutputIntents")), "SPDF-PDFA-004", "/pdf/catalog/outputIntents");
        yield return ("no print flag", Link(pdf, static link => link.Remove("F")), "SPDF-PDFA-006", "/pdf/pages/0/annotations/0");
        yield return ("hidden link", Link(pdf, static link => link["F"] = new CosInteger(6)), "SPDF-PDFA-006", "/pdf/pages/0/annotations/0");
        yield return ("note without appearance", Link(pdf, static link => link["Subtype"] = new CosName("Text")), "SPDF-PDFA-006", "/pdf/pages/0/annotations/0");
        yield return ("launch action", Link(pdf, static link => link["A"] = Action("Launch")), "SPDF-PDFA-007", "/pdf/objects/");
        yield return (
            "JavaScript on open",
            InvoicePdfs.ChangedCatalog(pdf, static root =>
            {
                var action = Action("JavaScript");
                action["JS"] = CosString.FromText("app.alert(1)");
                root["OpenAction"] = action;
            }),
            "SPDF-PDFA-007",
            "/pdf/objects/");
        yield return (
            "page actions",
            InvoicePdfs.ChangedPage(pdf, 0, static (_, page) => page["AA"] = new CosDictionary { ["O"] = Action("GoTo") }),
            "SPDF-PDFA-007",
            "/pdf/pages/0");
        yield return ("file without relationship", File(pdf, static (file, _) => file.Remove("AFRelationship")), "SPDF-PDFA-008", "/pdf/objects/");
        yield return ("file without MIME type", File(pdf, static (_, stream) => stream.Remove("Subtype")), "SPDF-PDFA-008", "/pdf/objects/");
        yield return ("file without association", InvoicePdfs.ChangedCatalog(pdf, static root => root.Remove("AF")), "SPDF-PDFA-008", "/pdf/objects/");
        yield return (
            "forms without appearances",
            InvoicePdfs.ChangedCatalog(pdf, static root => root["AcroForm"] = new CosDictionary
            {
                ["Fields"] = new CosArray(),
                ["NeedAppearances"] = CosBoolean.True,
            }),
            "SPDF-PDFA-009",
            "/pdf/catalog/acroForm");
        yield return ("DeviceCMYK", Painted(pdf, "0 0 0 1 k 10 10 20 20 re f"), "SPDF-PDFA-004", "/pdf/catalog/outputIntents");
        yield return ("DeviceCMYK space", Painted(pdf, "/DeviceCMYK cs 0 0 0 1 sc 10 10 20 20 re f"), "SPDF-PDFA-004", "/pdf/catalog/outputIntents");
        yield return (
            "no file identifier",
            Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(pdf).Replace("/ID [", "/Ix [", StringComparison.Ordinal)),
            "SPDF-PDFA-002",
            "/pdf/trailer");
        yield return (
            "PDF 2.0 header",
            Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(pdf).Replace("%PDF-1.7", "%PDF-2.0", StringComparison.Ordinal)),
            "SPDF-PDFA-002",
            "/pdf/header");
    }

    private static CosDictionary Action(string type) => new() { ["S"] = new CosName(type) };

    private static byte[] Link(byte[] pdf, Action<CosDictionary> change) => InvoicePdfs.Changed(pdf, (document, write) =>
    {
        var reference = (CosIndirectReference)InvoicePdfs.Annotations(document, document.Pages[0]).Single();
        var link = InvoicePdfs.Without((CosDictionary)document.GetObject(reference));
        change(link);
        write(reference, link);
    });

    // Changes the file specification and the dictionary of the embedded stream.
    private static byte[] File(byte[] pdf, Action<CosDictionary, CosDictionary> change) => InvoicePdfs.Changed(pdf, (document, write) =>
    {
        var reference = (CosIndirectReference)((CosArray)document.Resolve(document.Root["AF"])).Single();
        var specification = InvoicePdfs.Without((CosDictionary)document.GetObject(reference));
        var content = (CosIndirectReference)Dictionary(document, specification, "EF")["F"];
        var stream = (CosStream)document.GetObject(content);
        var copy = new CosStream(stream.Data);
        foreach (var (key, value) in stream.Dictionary)
        {
            copy.Dictionary[key] = value;
        }

        change(specification, copy.Dictionary);
        write(reference, specification);
        write(content, copy);
    });

    // Adds a content stream to the second page.
    private static byte[] Painted(byte[] pdf, string content) => InvoicePdfs.Changed(pdf, (document, write) =>
    {
        var page = InvoicePdfs.Without(document.Pages[1].Dictionary);
        var existing = document.Resolve(page["Contents"]) is CosArray array ? [.. array] : new List<CosObject> { page["Contents"] };
        existing.Add(write(null, new CosStream(Encoding.ASCII.GetBytes(content))));
        page["Contents"] = new CosArray(existing);
        write(document.Pages[1].Reference, page);
    });
}
