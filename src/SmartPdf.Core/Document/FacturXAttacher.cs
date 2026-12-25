using System.Globalization;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Document;

/// <summary>
/// Rewrites a document as a PDF/A-3b Factur-X invoice: every object reachable from the catalog is copied, and the
/// XML, the XMP metadata, the output intent and the Print flags of links are added.
/// </summary>
internal static class FacturXAttacher
{
    private const int Print = 4;

    /// <param name="source">The invoice PDF.</param>
    /// <param name="invoice">The XML to embed.</param>
    /// <param name="identification">What the metadata says about the XML.</param>
    /// <param name="fixLinks">Whether link annotations get the Print flag.</param>
    /// <param name="problems">Receives what cannot be read.</param>
    internal static CosRevision Attach(
        SourceDocument source,
        EmbeddedFile invoice,
        FacturXIdentification identification,
        bool fixLinks,
        ICollection<Diagnostic> problems)
    {
        var document = source.Document;
        var xmp = source.Metadata();
        var metadata = Metadata(source, xmp, identification);
        var writer = new CosWriter(PdfVersion.Pdf17);
        var catalog = writer.Reserve();
        var copier = new ObjectCopier(source, writer, problems) { Substitute = static _ => null };
        if (document.Trailer["Root"] is CosIndirectReference root)
        {
            copier.Map(root, catalog);
        }

        // An earlier invoice is replaced, wherever it is referenced.
        var replaced = new HashSet<string?>(StringComparer.Ordinal)
        {
            invoice.Name, xmp?.Value(XmpProperties.FacturX, "DocumentFileName") ?? invoice.Name,
        };
        var specification = EmbeddedFileWriter.Write(writer, invoice, metadata.Modified ?? metadata.Created);
        foreach (var old in source.EmbeddedFiles().OfType<CosIndirectReference>())
        {
            if (replaced.Contains(source.FileName(old)))
            {
                copier.Map(old, specification);
            }
        }

        // All numbers first, so that whatever refers to a page or a link finds the copy written here.
        CosIndirectReference[] pages = [.. document.Pages.Select(_ => copier.Reserve())];
        for (var i = 0; i < pages.Length; i++)
        {
            copier.Map(document.Pages[i].Reference, pages[i]);
        }

        var links = new List<(CosIndirectReference Target, CosDictionary Link)>();
        if (fixLinks)
        {
            var mapped = new HashSet<CosIndirectReference>();
            foreach (var item in document.Pages.SelectMany(page => Annotations(source, page)))
            {
                if (item is CosIndirectReference reference && Link(source, item) is { } link && mapped.Add(reference))
                {
                    var target = copier.Reserve();
                    copier.Map(reference, target);
                    links.Add((target, link));
                }
            }
        }

        for (var i = 0; i < pages.Length; i++)
        {
            writer.WriteObject(pages[i], Page(copier, document.Pages[i], fixLinks));
            PageCopy.CheckLength(writer);
        }

        foreach (var (target, link) in links)
        {
            writer.WriteObject(target, Printable(copier, link));
        }

        var catalogDictionary = Catalog(copier, writer, invoice.Name, specification, replaced);

        // PDF/UA-1 says nothing that the rewrite changes, so a claim of it is kept. Uncompressed, so that tools can
        // find the metadata without a PDF parser.
        var settings = new DocumentSettings(PdfA2b: false, PdfUA1: xmp?.Value(XmpProperties.PdfUA, "part") == "1") { PdfA3b = true };
        var packet = new CosStream(XmpMetadata.Create(metadata, settings));
        packet.Dictionary["Type"] = new CosName("Metadata");
        packet.Dictionary["Subtype"] = new CosName("XML");
        catalogDictionary["Metadata"] = writer.WriteObject(packet);
        writer.WriteObject(catalog, catalogDictionary);

        var trailer = new CosDictionary { ["Root"] = catalog };
        if (document.Trailer.TryGetValue("Info", out var info) && document.Resolve(info) is CosDictionary)
        {
            var copy = copier.Copy(info);
            trailer["Info"] = copy is CosDictionary ? writer.WriteObject(copy) : copy;
        }

        copier.Flush();
        PageCopy.CheckLength(writer);
        return writer.Finish(trailer);
    }

    private static IEnumerable<CosObject> Annotations(SourceDocument source, CosPage page) =>
        source.Value(page.Dictionary, "Annots") as CosArray ?? [];

    private static CosDictionary? Link(SourceDocument source, CosObject annotation) =>
        source.Document.Resolve(annotation) is CosDictionary dictionary
        && source.Value(dictionary, "Subtype") is CosName subtype
        && subtype.Equals("Link")
            ? dictionary
            : null;

    private static CosDictionary Printable(ObjectCopier copier, CosDictionary link)
    {
        var copy = (CosDictionary)copier.Copy(link);
        var flags = copier.Source.Value(link, "F") is CosInteger value ? value.Value : 0;
        copy["F"] = new CosInteger(flags | Print);
        return copy;
    }

    // Inherited attributes stay where they are: the page tree is copied as it is.
    private static CosDictionary Page(ObjectCopier copier, CosPage page, bool fixLinks)
    {
        var dictionary = new CosDictionary();
        foreach (var (key, value) in page.Dictionary)
        {
            if (key.ToString() is not "Annots")
            {
                dictionary[key] = copier.Copy(value);
                continue;
            }

            // A link that is referenced was mapped to its copy; only one written into the array is changed here.
            var annotations = new CosArray();
            foreach (var item in Annotations(copier.Source, page))
            {
                annotations.Add(fixLinks && item is CosDictionary && Link(copier.Source, item) is { } link
                    ? Printable(copier, link)
                    : copier.Copy(item));
            }

            dictionary[key] = annotations;
        }

        return dictionary;
    }

    private static CosDictionary Catalog(
        ObjectCopier copier,
        CosWriter writer,
        string invoiceName,
        CosIndirectReference invoice,
        HashSet<string?> replaced)
    {
        var source = copier.Source;
        var catalog = new CosDictionary { ["Type"] = new CosName("Catalog") };
        foreach (var (key, value) in source.Document.Root)
        {
            // /Version could claim PDF 2.0, which PDF/A-3 is not; the others are built here.
            if (key.ToString() is not ("Type" or "Version" or "Metadata" or "Names" or "AF" or "OutputIntents"))
            {
                catalog[key] = copier.Copy(value);
            }
        }

        var names = new CosDictionary();
        foreach (var (key, value) in source.Dictionary(source.Document.Root, "Names") ?? [])
        {
            if (key.ToString() is not "EmbeddedFiles")
            {
                names[key] = copier.Copy(value);
            }
        }

        var files = source.EmbeddedFileNames()
            .Where(file => !replaced.Contains(source.FileName(file.Value)))
            .Select(file => (file.Name, copier.Copy(file.Value)))
            .Append((CosString.FromText(invoiceName), invoice));
        names["EmbeddedFiles"] = EmbeddedFileWriter.NameTree([.. files]);
        catalog["Names"] = names;

        var associated = new CosArray();
        foreach (var item in source.Value(source.Document.Root, "AF") as CosArray ?? [])
        {
            if (!replaced.Contains(source.FileName(item)))
            {
                associated.Add(copier.Copy(item));
            }
        }

        associated.Add(invoice);
        catalog["AF"] = associated;

        catalog["OutputIntents"] = HasPdfAOutputIntent(source)
            ? copier.Copy(source.Document.Root["OutputIntents"])
            : new CosArray { OutputIntent.Write(writer) };
        return catalog;
    }

    private static bool HasPdfAOutputIntent(SourceDocument source) =>
        source.Value(source.Document.Root, "OutputIntents") is CosArray intents
        && intents.Any(item => source.Document.Resolve(item) is CosDictionary intent
            && source.Value(intent, "S") is CosName kind
            && kind.Equals("GTS_PDFA1")
            && source.Value(intent, "DestOutputProfile") is CosStream);

    // From the XMP metadata of the source, else from its document information dictionary.
    private static DocumentBuilder Metadata(SourceDocument source, XmpProperties? xmp, FacturXIdentification identification)
    {
        var info = source.Document.Trailer.TryGetValue("Info", out var value)
            ? source.Document.Resolve(value) as CosDictionary
            : null;

        CosString? Entry(string key) => info is null ? null : source.Value(info, key) as CosString;

        string? Text(string schema, string property, string key) =>
            xmp?.Value(schema, property) is { Length: > 0 } found ? found
            : Entry(key) is { } entry ? PdfTextString.Decode(entry)
            : null;

        DateTimeOffset? Date(string property, string key) =>
            DateTimeOffset.TryParse(
                xmp?.Value(XmpProperties.Xmp, property), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
                ? date
                : Entry(key) is { } entry ? PdfTextString.Date(entry) : null;

        return new DocumentBuilder
        {
            Title = Text(XmpProperties.DublinCore, "title", "Title"),
            Author = Text(XmpProperties.DublinCore, "creator", "Author"),
            Subject = Text(XmpProperties.DublinCore, "description", "Subject"),
            Language = xmp?.Value(XmpProperties.DublinCore, "language"),
            Keywords = Text(XmpProperties.Pdf, "Keywords", "Keywords"),
            CreatorTool = Text(XmpProperties.Xmp, "CreatorTool", "Creator"),
            Producer = Text(XmpProperties.Pdf, "Producer", "Producer"),
            Created = Date("CreateDate", "CreationDate"),
            Modified = Date("ModifyDate", "ModDate"),
            FacturX = identification,
        };
    }
}
