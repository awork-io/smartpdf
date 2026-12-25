namespace SmartPdf.Core.Cos;

/// <summary>
/// Flattens the page tree and applies the inheritable attributes (ISO 32000 §7.7.3).
/// </summary>
internal sealed class CosPageTree
{
    private readonly CosObjectStore _objects;
    private readonly HashSet<CosIndirectReference> _visited = [];
    private readonly List<CosPage> _pages = [];
    private long _contentCount;

    private CosPageTree(CosObjectStore objects) => _objects = objects;

    internal static IReadOnlyList<CosPage> Read(CosDictionary catalog, CosObjectStore objects)
    {
        if (!catalog.TryGetValue("Pages", out var value)
            || value is not CosIndirectReference reference
            || objects.LoadResolved(reference) is not CosDictionary root)
        {
            throw new CosFormatException("The catalog has no /Pages dictionary.");
        }

        var tree = new CosPageTree(objects);
        tree._visited.Add(reference);
        tree.Walk(reference, root, default, depth: 1);
        return tree._pages;
    }

    private void Walk(CosIndirectReference reference, CosDictionary node, Inherited inherited, int depth)
    {
        if (depth > CosLimits.MaxDepth)
        {
            throw new CosFormatException($"The page tree is deeper than {CosLimits.MaxDepth} levels.");
        }

        inherited = new Inherited(
            Rectangle(node, "MediaBox") ?? inherited.MediaBox,
            Rectangle(node, "CropBox") ?? inherited.CropBox,
            Rotation(node) ?? inherited.Rotate,
            Value(node, "Resources") as CosDictionary ?? inherited.Resources);

        var type = Value(node, "Type") as CosName;
        var isLeaf = type is not null && type.Equals("Page")
            || (type is null || !type.Equals("Pages")) && !node.ContainsKey("Kids");
        if (isLeaf)
        {
            _pages.Add(new CosPage(reference, node)
            {
                MediaBox = inherited.MediaBox,
                CropBox = inherited.CropBox ?? inherited.MediaBox,
                Rotate = inherited.Rotate ?? 0,
                Resources = inherited.Resources ?? [],
                Contents = Contents(reference, node),
            });
            return;
        }

        var kids = Value(node, "Kids") as CosArray
            ?? throw new CosFormatException($"The page tree node {reference} has no /Kids array.");
        foreach (var kid in kids)
        {
            if (kid is not CosIndirectReference child)
            {
                throw new CosFormatException($"The page tree node {reference} has a kid that is not a reference.");
            }

            if (!_visited.Add(child))
            {
                throw new CosFormatException($"The page tree lists {child} more than once: a cycle or a shared node.");
            }

            var dictionary = _objects.LoadResolved(child) as CosDictionary
                ?? throw new CosFormatException($"The page tree node {child} is missing or not a dictionary.");
            Walk(child, dictionary, inherited, depth + 1);
        }
    }

    private CosObject Value(CosDictionary node, string key) =>
        node.TryGetValue(key, out var value) ? _objects.LoadResolved(value) : CosNull.Instance;

    private CosRectangle? Rectangle(CosDictionary node, string key)
    {
        if (Value(node, key) is not CosArray { Count: 4 } array)
        {
            return null;
        }

        Span<double> values = stackalloc double[4];
        for (var i = 0; i < 4; i++)
        {
            switch (_objects.LoadResolved(array[i]))
            {
                case CosInteger integer:
                    values[i] = integer.Value;
                    break;
                case CosReal real:
                    values[i] = real.Value;
                    break;
                default:
                    return null;
            }
        }

        // Any two diagonally opposite corners are allowed (§7.9.5).
        return new CosRectangle(
            Math.Min(values[0], values[2]),
            Math.Min(values[1], values[3]),
            Math.Max(values[0], values[2]),
            Math.Max(values[1], values[3]));
    }

    private int? Rotation(CosDictionary node) =>
        Value(node, "Rotate") is CosInteger rotate && rotate.Value % 90 == 0
            ? (int)(((rotate.Value % 360) + 360) % 360)
            : null;

    private List<CosStream> Contents(CosIndirectReference page, CosDictionary node)
    {
        var value = Value(node, "Contents");
        var items = value switch
        {
            CosNull => new CosArray(),
            CosArray array => array,
            _ => new CosArray { value },
        };

        // Pages may share one array, so the total is bounded, not only the array.
        _contentCount += items.Count;
        if (_contentCount > CosLimits.MaxEntries)
        {
            throw new CosFormatException($"The pages list more than {CosLimits.MaxEntries} content streams.");
        }

        var streams = new List<CosStream>(items.Count);
        foreach (var item in items)
        {
            switch (_objects.LoadResolved(item))
            {
                case CosStream stream:
                    streams.Add(stream);
                    break;
                case CosNull:
                    break;
                default:
                    throw new CosFormatException($"The page {page} has a /Contents entry that is not a stream.");
            }
        }

        return streams;
    }

    private readonly record struct Inherited(
        CosRectangle? MediaBox,
        CosRectangle? CropBox,
        int? Rotate,
        CosDictionary? Resources);
}
