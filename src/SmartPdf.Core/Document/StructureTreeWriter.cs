using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>
/// Writes <c>/StructTreeRoot</c>, its elements and the parent tree that maps marked content back to them
/// (ISO 32000-1 §14.7).
/// </summary>
internal static class StructureTreeWriter
{
    internal static CosIndirectReference Write(
        CosWriter writer,
        StructureElement documentElement,
        IReadOnlyList<DocumentPage> pages,
        IReadOnlyList<CosIndirectReference> pageReferences)
    {
        var root = writer.Reserve();
        var references = new Dictionary<StructureElement, CosIndirectReference>();
        var documentReference = WriteElement(writer, documentElement, root, pageReferences, references);

        // Keys are the /StructParents values of the pages; each array is indexed by MCID.
        var numbers = new CosArray();
        foreach (var page in pages)
        {
            if (page.MarkedElements.Count > 0)
            {
                numbers.Add(new CosInteger(page.Index));
                numbers.Add(writer.WriteObject(new CosArray(page.MarkedElements.Select(element => references[element]))));
            }
        }

        writer.WriteObject(root, new CosDictionary
        {
            ["Type"] = new CosName("StructTreeRoot"),
            ["K"] = documentReference,
            ["ParentTree"] = writer.WriteObject(new CosDictionary { ["Nums"] = numbers }),
            ["ParentTreeNextKey"] = new CosInteger(pages.Count),
        });
        return root;
    }

    private static CosIndirectReference WriteElement(
        CosWriter writer,
        StructureElement element,
        CosIndirectReference parent,
        IReadOnlyList<CosIndirectReference> pageReferences,
        Dictionary<StructureElement, CosIndirectReference> references)
    {
        var reference = writer.Reserve();
        references.Add(element, reference);

        var kids = new CosArray();
        foreach (var kid in element.Kids)
        {
            if (kid is StructureElement child)
            {
                kids.Add(WriteElement(writer, child, reference, pageReferences, references));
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
        if (!string.IsNullOrEmpty(element.AlternateText))
        {
            dictionary["Alt"] = CosString.FromText(element.AlternateText);
        }

        dictionary["K"] = kids;
        writer.WriteObject(reference, dictionary);
        return reference;
    }
}
