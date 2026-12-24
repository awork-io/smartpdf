using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>
/// Writes <c>/Outlines</c>: a tree of bookmarks with every item open (ISO 32000-1 §12.3.3).
/// </summary>
internal static class OutlineWriter
{
    /// <param name="writer">The file writer.</param>
    /// <param name="entries">The bookmarks in reading order. Each is a child of the last one with a lower level.</param>
    /// <param name="pages">The page objects.</param>
    /// <param name="elements">
    /// The structure element objects, to write structure destinations as PDF/UA-2 requires; otherwise <c>null</c>.
    /// </param>
    /// <returns>The outline dictionary.</returns>
    internal static CosIndirectReference Write(
        CosWriter writer,
        IReadOnlyList<OutlineEntry> entries,
        IReadOnlyList<CosIndirectReference> pages,
        IReadOnlyDictionary<StructureElement, CosIndirectReference>? elements = null)
    {
        var root = writer.Reserve();
        CosIndirectReference[] references = [.. entries.Select(_ => writer.Reserve())];

        // Index -1 is the root.
        var parents = new int[entries.Count];
        var children = new Dictionary<int, List<int>> { [-1] = [] };
        var descendants = new int[entries.Count];
        var open = new Stack<int>();
        for (var i = 0; i < entries.Count; i++)
        {
            while (open.Count > 0 && entries[open.Peek()].Level >= entries[i].Level)
            {
                open.Pop();
            }

            parents[i] = open.Count > 0 ? open.Peek() : -1;
            children[parents[i]].Add(i);
            children.Add(i, []);
            foreach (var ancestor in open)
            {
                descendants[ancestor]++;
            }

            open.Push(i);
        }

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var siblings = children[parents[i]];
            var position = siblings.IndexOf(i);
            var dictionary = new CosDictionary
            {
                ["Title"] = CosString.FromText(entry.Title),
                ["Parent"] = parents[i] < 0 ? root : references[parents[i]],
            };
            if (position > 0)
            {
                dictionary["Prev"] = references[siblings[position - 1]];
            }

            if (position < siblings.Count - 1)
            {
                dictionary["Next"] = references[siblings[position + 1]];
            }

            if (children[i].Count > 0)
            {
                dictionary["First"] = references[children[i][0]];
                dictionary["Last"] = references[children[i][^1]];
                dictionary["Count"] = new CosInteger(descendants[i]);
            }

            var destination = Destination(pages[entry.PageIndex], entry);
            if (elements is not null && entry.Element is { } element)
            {
                // PDF 2.0 names the structure element next to the page (ISO 32000-2 §12.6.4.2).
                dictionary["A"] = new CosDictionary
                {
                    ["Type"] = new CosName("Action"),
                    ["S"] = new CosName("GoTo"),
                    ["D"] = destination,
                    ["SD"] = Destination(elements[element], entry),
                };
            }
            else
            {
                dictionary["Dest"] = destination;
            }

            writer.WriteObject(references[i], dictionary);
        }

        writer.WriteObject(root, new CosDictionary
        {
            ["Type"] = new CosName("Outlines"),
            ["First"] = references[children[-1][0]],
            ["Last"] = references[children[-1][^1]],
            ["Count"] = new CosInteger(entries.Count),
        });
        return root;
    }

    // A null zoom keeps the zoom of the reader.
    private static CosArray Destination(CosIndirectReference target, OutlineEntry entry) =>
        new() { target, new CosName("XYZ"), new CosReal(entry.X), new CosReal(entry.Y), CosNull.Instance };
}
