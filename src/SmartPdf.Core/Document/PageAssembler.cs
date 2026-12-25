using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Document;

/// <summary>Writes a new document from pages of existing ones, with only what those pages need.</summary>
internal static class PageAssembler
{
    internal static CosRevision Assemble(IReadOnlyList<SelectedPage> pages, ICollection<Diagnostic> problems)
    {
        if (pages.Count > CosLimits.MaxEntries)
        {
            throw new CosFormatException("The result would have too many pages.");
        }

        var sources = pages.Select(static page => page.Source).Distinct().ToArray();
        var writer = new CosWriter(sources.Any(static s => s.Document.Version.Major >= 2) ? PdfVersion.Pdf20 : PdfVersion.Pdf17);
        var catalog = writer.Reserve();
        var pageTree = writer.Reserve();
        CosIndirectReference[] references = [.. pages.Select(_ => writer.Reserve())];
        var outlines = new List<ImportedOutline>();

        foreach (var source in sources)
        {
            ReportLosses(source, problems);
            var copier = new ObjectCopier(source, writer, problems) { Substitute = node => LeftOut(source, node), DropsTags = true };
            var included = pages.Where(page => page.Source == source).Select(static page => page.Index).ToHashSet();

            // A link to a repeated page leads to its first copy; one to a left-out page leads nowhere.
            for (var i = pages.Count - 1; i >= 0; i--)
            {
                if (pages[i].Source == source)
                {
                    copier.Map(source.Document.Pages[pages[i].Index].Reference, references[i]);
                }
            }

            for (var i = 0; i < pages.Count; i++)
            {
                if (pages[i].Source == source)
                {
                    Page(copier, writer, source.Document.Pages[pages[i].Index], references[i], pageTree, included, problems);
                    PageCopy.CheckLength(writer);
                }
            }

            outlines.AddRange(OutlineImporter.Read(copier, included));
            copier.Flush();
        }

        writer.WriteObject(pageTree, new CosDictionary
        {
            ["Type"] = new CosName("Pages"),
            ["Kids"] = new CosArray(references),
            ["Count"] = new CosInteger(references.Length),
        });
        var root = new CosDictionary { ["Type"] = new CosName("Catalog"), ["Pages"] = pageTree };
        if (outlines.Count > 0)
        {
            root["Outlines"] = OutlineImporter.Write(writer, outlines);
        }

        var languages = sources.Select(static s => s.Value(s.Document.Root, "Lang") as CosString).ToArray();
        if (languages[0] is { } language && languages.All(other => other?.Bytes.Span.SequenceEqual(language.Bytes.Span) == true))
        {
            root["Lang"] = language;
        }

        writer.WriteObject(catalog, root);
        return writer.Finish(new CosDictionary { ["Root"] = catalog });
    }

    private static void Page(
        ObjectCopier copier,
        CosWriter writer,
        CosPage page,
        CosIndirectReference reference,
        CosIndirectReference pageTree,
        IReadOnlySet<int> included,
        ICollection<Diagnostic> problems)
    {
        // Article beads and tagged tab order belong to structures that stay behind.
        var dictionary = PageCopy.Dictionary(copier, page, pageTree, problems, static name => name is not ("StructParents" or "B" or "Tabs"));
        var (annotations, widgets) = PageAnnotationCopier.Copy(copier, writer, page, reference, included, problems);
        if (annotations.Count > 0)
        {
            dictionary["Annots"] = annotations;
        }

        var contents = PageCopy.Contents(copier, page);
        var resources = widgets.Count == 0 ? null : PageCopy.OwnResources(copier, page);
        var fields = resources is null ? string.Empty : PageAnnotationCopier.Flatten(copier, widgets, resources);
        if (widgets.Count > 0)
        {
            problems.Add(OperationProblems.FieldsFlattened(copier.Source.Path));
        }

        if (fields.Length > 0)
        {
            var balance = ContentStateBalance.Measure(copier.Source.DecodedContent(page));
            dictionary["Resources"] = resources!;
            dictionary["Contents"] = PageCopy.Wrap(writer, contents, balance, before: string.Empty, after: fields);
        }
        else
        {
            dictionary["Resources"] = copier.Shared(page.Resources);
            if (contents.Count > 0)
            {
                dictionary["Contents"] = new CosArray(contents);
            }
        }

        writer.WriteObject(reference, dictionary);
    }

    // The nodes of the source that have no place in the new document.
    private static CosNull? LeftOut(SourceDocument source, CosDictionary node) =>
        source.Value(node, "Type") is CosName type
        && type.ToString() is "Catalog" or "Pages" or "Page" or "StructTreeRoot" or "StructElem" or "Outlines"
            ? CosNull.Instance
            : null;

    private static void ReportLosses(SourceDocument source, ICollection<Diagnostic> problems)
    {
        var root = source.Document.Root;
        var lost = new List<string>();
        if (root.ContainsKey("StructTreeRoot"))
        {
            lost.Add("tags (accessibility)");
        }

        if (root.ContainsKey("AF") || source.Dictionary(root, "Names")?.ContainsKey("EmbeddedFiles") == true)
        {
            lost.Add("attachments");
        }

        if (root.ContainsKey("OCProperties"))
        {
            lost.Add("layer settings");
        }

        if (root.ContainsKey("PageLabels"))
        {
            lost.Add("page labels");
        }

        if (lost.Count > 0)
        {
            problems.Add(OperationProblems.NotCarriedOver(source.Path, string.Join(", ", lost)));
        }

        if (source.IsSigned)
        {
            problems.Add(OperationProblems.SignaturesInvalidated(source.Path));
        }
    }
}
