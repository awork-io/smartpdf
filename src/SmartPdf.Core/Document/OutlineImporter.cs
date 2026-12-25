using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>
/// Reads the bookmarks of sources, keeps those that still lead somewhere, and writes them as one tree.
/// </summary>
internal static class OutlineImporter
{
    /// <summary>The bookmarks of a source that point to included pages or elsewhere.</summary>
    internal static List<ImportedOutline> Read(ObjectCopier copier, IReadOnlySet<int> includedPages)
    {
        var source = copier.Source;
        var budget = CosLimits.MaxEntries;
        return source.Dictionary(source.Document.Root, "Outlines") is { } root
            ? Items(root, depth: 0, [])
            : [];

        List<ImportedOutline> Items(CosDictionary parent, int depth, HashSet<CosIndirectReference> visited)
        {
            var items = new List<ImportedOutline>();
            parent.TryGetValue("First", out var next);
            while (depth < CosLimits.MaxDepth && next is CosIndirectReference reference && visited.Add(reference)
                && budget-- > 0 && source.Document.Resolve(reference) is CosDictionary item)
            {
                var children = Items(item, depth + 1, visited);
                var entries = Entries(item);
                if (entries.ContainsKey("Dest") || entries.ContainsKey("A") || children.Count > 0)
                {
                    items.Add(new ImportedOutline
                    {
                        Entries = entries,
                        Open = source.Value(item, "Count") is not CosInteger { Value: < 0 },
                        Children = children,
                    });
                }

                item.TryGetValue("Next", out next);
            }

            return items;
        }

        // Title, style and target of one item.
        CosDictionary Entries(CosDictionary item)
        {
            var entries = new CosDictionary
            {
                ["Title"] = source.Value(item, "Title") as CosString ?? CosString.FromText(string.Empty),
            };
            foreach (var key in (ReadOnlySpan<string>)["C", "F"])
            {
                if (item.TryGetValue(key, out var value))
                {
                    entries[key] = copier.Copy(value);
                }
            }

            var action = source.Dictionary(item, "A");
            var goTo = action is not null && source.Value(action, "S") is CosName type && type.Equals("GoTo");
            var destination = item.TryGetValue("Dest", out var direct) ? direct
                : goTo && action!.TryGetValue("D", out var target) ? target
                : null;
            if (destination is not null)
            {
                if (source.Destination(destination) is { } explicitDestination
                    && source.PageIndex(explicitDestination[0]) is { } page && includedPages.Contains(page))
                {
                    entries["Dest"] = copier.Copy(explicitDestination);
                }
            }
            else if (action is not null)
            {
                entries["A"] = copier.Copy(action);
            }

            return entries;
        }
    }

    /// <summary>Writes the items as the outline tree of the document and returns its root.</summary>
    internal static CosIndirectReference Write(CosWriter writer, IReadOnlyList<ImportedOutline> items)
    {
        var root = writer.Reserve();
        var dictionary = new CosDictionary { ["Type"] = new CosName("Outlines") };
        Level(writer, items, root, dictionary);
        dictionary["Count"] = new CosInteger(items.Sum(static item => 1 + (item.Open ? item.VisibleDescendants : 0)));
        writer.WriteObject(root, dictionary);
        return root;
    }

    private static void Level(
        CosWriter writer,
        IReadOnlyList<ImportedOutline> items,
        CosIndirectReference parent,
        CosDictionary parentDictionary)
    {
        CosIndirectReference[] references = [.. items.Select(_ => writer.Reserve())];
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var dictionary = item.Entries;
            dictionary["Parent"] = parent;
            if (i > 0)
            {
                dictionary["Prev"] = references[i - 1];
            }

            if (i < items.Count - 1)
            {
                dictionary["Next"] = references[i + 1];
            }

            if (item.Children.Count > 0)
            {
                Level(writer, item.Children, references[i], dictionary);
                var count = item.VisibleDescendants;
                dictionary["Count"] = new CosInteger(item.Open ? count : -count);
            }

            writer.WriteObject(references[i], dictionary);
        }

        if (items.Count > 0)
        {
            parentDictionary["First"] = references[0];
            parentDictionary["Last"] = references[^1];
        }
    }
}
