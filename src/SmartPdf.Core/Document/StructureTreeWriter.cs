using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>
/// Writes <c>/StructTreeRoot</c>, its elements and the parent tree that maps marked content back to them
/// (ISO 32000-1 §14.7). In PDF 2.0 every element is in the PDF 2.0 namespace (ISO 32000-2 §14.7.4).
/// </summary>
internal static class StructureTreeWriter
{
    private const string Pdf20Namespace = "http://iso.org/pdf2/ssn";

    /// <returns>The <c>/StructTreeRoot</c> and the object of every element.</returns>
    internal static (CosIndirectReference Root, IReadOnlyDictionary<StructureElement, CosIndirectReference> Elements) Write(
        CosWriter writer,
        StructureElement documentElement,
        IReadOnlyList<DocumentPage> pages,
        IReadOnlyList<CosIndirectReference> pageReferences,
        IReadOnlyList<IReadOnlyList<CosIndirectReference>> annotationReferences,
        bool pdf20)
    {
        var root = writer.Reserve();
        var structureNamespace = pdf20
            ? writer.WriteObject(new CosDictionary
            {
                ["Type"] = new CosName("Namespace"),
                ["NS"] = CosString.FromText(Pdf20Namespace),
            })
            : null;
        var references = new Dictionary<StructureElement, CosIndirectReference>();
        var documentReference = WriteElement(
            writer, documentElement, root, structureNamespace, pageReferences, annotationReferences, references);

        // Keys are first the /StructParents of the pages, each with an array indexed by MCID, then the /StructParent
        // of every annotation. Number trees are sorted by key.
        var numbers = new CosArray();
        foreach (var page in pages)
        {
            if (page.MarkedElements.Count > 0)
            {
                numbers.Add(new CosInteger(page.Index));
                numbers.Add(writer.WriteObject(new CosArray(page.MarkedElements.Select(element => references[element]))));
            }
        }

        var key = pages.Count;
        for (var i = 0; i < pages.Count; i++)
        {
            foreach (var annotation in pages[i].Annotations)
            {
                numbers.Add(new CosInteger(key++));
                numbers.Add(references[annotation.Element]);
            }
        }

        var dictionary = new CosDictionary
        {
            ["Type"] = new CosName("StructTreeRoot"),
            ["K"] = documentReference,
            ["ParentTree"] = writer.WriteObject(new CosDictionary { ["Nums"] = numbers }),
            ["ParentTreeNextKey"] = new CosInteger(key),
        };
        if (structureNamespace is not null)
        {
            dictionary["Namespaces"] = new CosArray { structureNamespace };
        }

        if (IdTree(writer, references) is { } idTree)
        {
            dictionary["IDTree"] = idTree;
        }

        writer.WriteObject(root, dictionary);
        return (root, references);
    }

    // The name tree that finds an element by its identifier; its keys are sorted by their bytes.
    private static CosIndirectReference? IdTree(CosWriter writer, Dictionary<StructureElement, CosIndirectReference> references)
    {
        var entries = references
            .Where(static pair => pair.Key.Id is not null)
            .Select(static pair => (Key: CosString.FromText(pair.Key.Id!), Element: pair.Value))
            .ToList();
        if (entries.Count == 0)
        {
            return null;
        }

        entries.Sort(static (a, b) => a.Key.Bytes.Span.SequenceCompareTo(b.Key.Bytes.Span));
        var names = new CosArray();
        foreach (var (key, element) in entries)
        {
            names.Add(key);
            names.Add(element);
        }

        return writer.WriteObject(new CosDictionary { ["Names"] = names });
    }

    private static CosIndirectReference WriteElement(
        CosWriter writer,
        StructureElement element,
        CosIndirectReference parent,
        CosIndirectReference? structureNamespace,
        IReadOnlyList<CosIndirectReference> pageReferences,
        IReadOnlyList<IReadOnlyList<CosIndirectReference>> annotationReferences,
        Dictionary<StructureElement, CosIndirectReference> references)
    {
        var reference = writer.Reserve();
        references.Add(element, reference);

        var kids = new CosArray();
        foreach (var kid in element.Kids)
        {
            if (kid is StructureElement child)
            {
                kids.Add(WriteElement(writer, child, reference, structureNamespace, pageReferences, annotationReferences, references));
            }
            else if (kid is AnnotationReference annotation)
            {
                kids.Add(new CosDictionary
                {
                    ["Type"] = new CosName("OBJR"),
                    ["Pg"] = pageReferences[annotation.PageIndex],
                    ["Obj"] = annotationReferences[annotation.PageIndex][annotation.Index],
                });
            }
            else
            {
                var content = (MarkedContentReference)kid;
                kids.Add(new CosDictionary
                {
                    ["Type"] = new CosName("MCR"),
                    ["Pg"] = pageReferences[content.PageIndex],
                    ["MCID"] = new CosInteger(content.Mcid),
                });
            }
        }

        var dictionary = new CosDictionary
        {
            ["Type"] = new CosName("StructElem"),
            ["S"] = new CosName(element.Role.ToString()),
            ["P"] = parent,
        };
        if (element.Id is { } id)
        {
            dictionary["ID"] = CosString.FromText(id);
        }

        if (!string.IsNullOrEmpty(element.AlternateText))
        {
            dictionary["Alt"] = CosString.FromText(element.AlternateText);
        }

        if (element.Attributes is { } attributes)
        {
            dictionary["A"] = structureNamespace is null ? attributes : ToPdf20(attributes);
        }

        if (structureNamespace is not null)
        {
            dictionary["NS"] = structureNamespace;
        }

        dictionary["K"] = kids;
        writer.WriteObject(reference, dictionary);
        return reference;
    }

    // PDF/UA-2 does not allow /ListNumbering /None on a list with labels. PDF 2.0 has /Unordered for bullets and dashes.
    private static CosDictionary ToPdf20(CosDictionary attributes)
    {
        if (!attributes.TryGetValue("ListNumbering", out var numbering) || !new CosName("None").Equals(numbering))
        {
            return attributes;
        }

        var copy = new CosDictionary();
        foreach (var (key, value) in attributes)
        {
            copy[key] = value;
        }

        copy["ListNumbering"] = new CosName("Unordered");
        return copy;
    }
}
