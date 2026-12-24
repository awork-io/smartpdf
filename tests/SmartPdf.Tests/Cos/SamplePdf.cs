using System.Text;
using SmartPdf.Core.Cos;
using UglyToad.PdfPig;

namespace SmartPdf.Tests.Cos;

/// <summary>Minimal single-page document: Catalog -> Pages -> Page + Flate content stream.</summary>
internal static class SamplePdf
{
    internal const double PageWidth = 595.276;
    internal const double PageHeight = 841.89;
    internal const string Content = "72 72 m 200 200 l S";

    /// <summary>
    /// PdfPig 0.1.10 rejects a 2.0 header in strict mode, so only 1.7 is parsed strictly; qpdf covers 2.0.
    /// </summary>
    internal static ParsingOptions Parsing(PdfVersion version) => new() { UseLenientParsing = version == PdfVersion.Pdf20 };

    internal static CosRevision Create(
        PdfVersion version = PdfVersion.Pdf17,
        Action<CosWriter, CosDictionary>? extendCatalog = null,
        ICosObjectTransform? transform = null)
    {
        var writer = new CosWriter(version, transform);
        var catalog = writer.Reserve();
        var pages = writer.Reserve();
        var page = writer.Reserve();
        var contents = writer.Reserve();

        var catalogDictionary = new CosDictionary { ["Type"] = new CosName("Catalog"), ["Pages"] = pages };
        extendCatalog?.Invoke(writer, catalogDictionary);

        writer.WriteObject(catalog, catalogDictionary);
        writer.WriteObject(pages, new CosDictionary
        {
            ["Type"] = new CosName("Pages"),
            ["Kids"] = new CosArray { page },
            ["Count"] = new CosInteger(1),
        });
        writer.WriteObject(page, new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = pages,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosReal(PageWidth), new CosReal(PageHeight) },
            ["Resources"] = new CosDictionary(),
            ["Contents"] = contents,
        });
        writer.WriteObject(contents, new CosStream(Encoding.ASCII.GetBytes(Content), CosStreamCompression.Flate));

        return writer.Finish(new CosDictionary { ["Root"] = catalog });
    }
}
