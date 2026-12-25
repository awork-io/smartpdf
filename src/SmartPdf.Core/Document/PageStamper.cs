using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Document;

/// <summary>
/// Rewrites a whole document with the pages of an overlay painted onto its pages. Everything that the catalog
/// reaches is copied, so bookmarks, forms, tags and attachments stay.
/// </summary>
internal static class PageStamper
{
    /// <param name="source">The document to stamp.</param>
    /// <param name="overlay">A rendered document with one page for every page of <paramref name="source"/>.</param>
    /// <param name="behind">Whether the overlay is painted before the page content.</param>
    /// <param name="encryption">Encrypts the result.</param>
    /// <param name="problems">Receives what goes wrong.</param>
    internal static CosRevision Stamp(
        SourceDocument source,
        SourceDocument overlay,
        bool behind,
        PdfEncryption? encryption,
        ICollection<Diagnostic> problems)
    {
        var document = source.Document;
        var transform = encryption is null ? null : new CosEncryptionTransform(encryption);
        var writer = new CosWriter(
            document.Version.Major >= 2 || transform is not null ? PdfVersion.Pdf20 : PdfVersion.Pdf17, transform);
        var catalog = writer.Reserve();
        var pageTree = writer.Reserve();
        CosIndirectReference[] pages = [.. document.Pages.Select(_ => writer.Reserve())];
        var copier = new ObjectCopier(source, writer, problems) { Substitute = Replaced };
        var stamps = new ObjectCopier(overlay, writer, problems) { Substitute = static _ => null };
        for (var i = 0; i < pages.Length; i++)
        {
            copier.Map(document.Pages[i].Reference, pages[i]);
        }

        if (document.Trailer.TryGetValue("Root", out var trailerRoot) && trailerRoot is CosIndirectReference rootReference)
        {
            copier.Map(rootReference, catalog);
        }

        for (var i = 0; i < pages.Length; i++)
        {
            Page(copier, stamps, writer, i, pages[i], pageTree, behind, problems);
            PageCopy.CheckLength(writer);
        }

        var root = new CosDictionary();
        foreach (var (key, value) in document.Root)
        {
            // The page tree is new, the header gives the version and /Perms belongs to a signature.
            if (key.ToString() is not ("Pages" or "Version" or "Perms"))
            {
                root[key] = copier.Copy(value);
            }
        }

        root["Pages"] = pageTree;
        var trailer = new CosDictionary { ["Root"] = catalog };
        if (document.Trailer.TryGetValue("Info", out var info))
        {
            trailer["Info"] = copier.Copy(info);
        }

        writer.WriteObject(pageTree, new CosDictionary
        {
            ["Type"] = new CosName("Pages"),
            ["Kids"] = new CosArray(pages),
            ["Count"] = new CosInteger(pages.Length),
        });
        writer.WriteObject(catalog, root);
        copier.Flush();
        stamps.Flush();
        if (source.IsSigned)
        {
            problems.Add(OperationProblems.SignaturesInvalidated(source.Path));
        }

        return writer.Finish(trailer);

        // Whatever still refers to the old page tree gets the new one.
        CosObject? Replaced(CosDictionary node) => source.Value(node, "Type") is CosName type && type.Equals("Pages")
            ? pageTree
            : null;
    }

    private static void Page(
        ObjectCopier copier,
        ObjectCopier stamps,
        CosWriter writer,
        int index,
        CosIndirectReference reference,
        CosIndirectReference pageTree,
        bool behind,
        ICollection<Diagnostic> problems)
    {
        var source = copier.Source;
        var page = source.Document.Pages[index];
        var stamp = stamps.Source.Document.Pages[index];
        var dictionary = PageCopy.Dictionary(copier, page, pageTree, problems, static _ => true);
        var annotations = new CosArray(
            (page.Dictionary.TryGetValue("Annots", out var value) && source.Document.Resolve(value) is CosArray existing
                ? existing.AsEnumerable()
                : []).Select(copier.Copy));

        var placement = Placement(PageCopy.VisibleBox(source, page, problems), page.Rotate);
        foreach (var link in Links(stamps, stamp, placement))
        {
            annotations.Add(writer.WriteObject(link));
        }

        if (annotations.Count > 0)
        {
            dictionary["Annots"] = annotations;
        }

        var contents = PageCopy.Contents(copier, page);
        if (stamp.Contents.Count == 0)
        {
            dictionary["Resources"] = copier.Shared(page.Resources);
            if (contents.Count > 0)
            {
                dictionary["Contents"] = new CosArray(contents);
            }
        }
        else
        {
            var resources = PageCopy.OwnResources(copier, page);
            var name = PageCopy.AddForm(resources, "SpStamp", writer.WriteObject(Form(stamps, stamp)));

            // Marked as an artifact so that screen readers skip it in tagged files.
            var paint = "/Artifact BMC\n" + PageCopy.PaintForm(name, placement) + "EMC\n";
            var balance = ContentStateBalance.Measure(source.DecodedContent(page));
            dictionary["Resources"] = resources;
            dictionary["Contents"] = behind
                ? PageCopy.Wrap(writer, contents, balance, before: paint, after: string.Empty)
                : PageCopy.Wrap(writer, contents, balance, before: string.Empty, after: paint);
        }

        writer.WriteObject(reference, dictionary);
    }

    // The single content stream of a rendered page, with its resources, as a form of the page's size.
    private static CosStream Form(ObjectCopier stamps, CosPage stamp)
    {
        var content = stamp.Contents[0];
        var form = new CosStream(content.Data);
        form.Dictionary["Type"] = new CosName("XObject");
        form.Dictionary["Subtype"] = new CosName("Form");
        form.Dictionary["BBox"] = PageCopy.Rectangle(stamp.MediaBox!.Value);
        form.Dictionary["Resources"] = stamps.Copy(stamp.Resources);
        if (content.Dictionary.TryGetValue("Filter", out var filter))
        {
            form.Dictionary["Filter"] = stamps.Copy(filter);
        }

        return form;
    }

    // Maps the page as it is shown, origin at its lower left, to the user space of the page (ISO 32000-2 §7.7.3).
    private static double[] Placement(CosRectangle box, int rotate) => rotate switch
    {
        90 => [0, 1, -1, 0, box.Right, box.Bottom],
        180 => [-1, 0, 0, -1, box.Right, box.Top],
        270 => [0, -1, 1, 0, box.Left, box.Top],
        _ => [1, 0, 0, 1, box.Left, box.Bottom],
    };

    // Web links of the overlay, moved to where the stamp shows them.
    private static IEnumerable<CosDictionary> Links(ObjectCopier stamps, CosPage stamp, double[] matrix)
    {
        var overlay = stamps.Source;
        if (overlay.Value(stamp.Dictionary, "Annots") is not CosArray annotations)
        {
            yield break;
        }

        foreach (var item in annotations)
        {
            if (overlay.Document.Resolve(item) is not CosDictionary annotation
                || overlay.Dictionary(annotation, "A") is not { } action
                || !action.ContainsKey("URI")
                || overlay.Value(annotation, "Rect") is not CosArray { Count: 4 } rectangle)
            {
                continue;
            }

            var values = rectangle.Select(static value => value is CosReal real ? real.Value : ((CosInteger)value).Value).ToArray();
            var (x1, y1) = Move(values[0], values[1]);
            var (x2, y2) = Move(values[2], values[3]);
            var link = new CosDictionary();
            foreach (var (key, value) in annotation)
            {
                if (key.ToString() is not ("Rect" or "StructParent" or "A"))
                {
                    link[key] = stamps.Copy(value);
                }
            }

            link["Rect"] = PageCopy.Rectangle(new CosRectangle(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2)));
            link["A"] = stamps.Copy(action);
            yield return link;
        }

        (double X, double Y) Move(double x, double y) =>
            ((matrix[0] * x) + (matrix[2] * y) + matrix[4], (matrix[1] * x) + (matrix[3] * y) + matrix[5]);
    }
}
