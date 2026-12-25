using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>An existing PDF as an input of an operation: its pages and destinations by name.</summary>
internal sealed class SourceDocument
{
    private readonly Dictionary<CosIndirectReference, int> _pages = [];
    private readonly Dictionary<CosStream, ReadOnlyMemory<byte>> _decoded = new(ReferenceEqualityComparer.Instance);
    private Dictionary<string, CosObject>? _names;
    private long _decodedLength;
    private long _contentLength;

    internal SourceDocument(CosDocument document, string path)
    {
        Document = document;
        Path = path;
        for (var i = 0; i < document.Pages.Count; i++)
        {
            _pages.Add(document.Pages[i].Reference, i);
        }
    }

    internal CosDocument Document { get; }

    /// <summary>The path that diagnostics about this file carry.</summary>
    internal string Path { get; }

    internal bool IsSigned =>
        Dictionary(Document.Root, "AcroForm") is { } form && Value(form, "SigFlags") is CosInteger flags && (flags.Value & 1) != 0;

    /// <summary>The entry of a dictionary with references followed, <see cref="CosNull"/> if there is none.</summary>
    internal CosObject Value(CosDictionary dictionary, string key) =>
        dictionary.TryGetValue(key, out var value) ? Document.Resolve(value) : CosNull.Instance;

    internal CosDictionary? Dictionary(CosDictionary owner, string key) => Value(owner, key) as CosDictionary;

    internal int? PageIndex(CosObject reference) =>
        reference is CosIndirectReference page && _pages.TryGetValue(page, out var index) ? index : null;

    /// <summary>
    /// The content of a page, decoded and joined. Streams that cannot be decoded are left out, and so is everything
    /// once the content of all pages reaches the limit for a document.
    /// </summary>
    internal byte[] DecodedContent(CosPage page)
    {
        var content = new MemoryStream();
        foreach (var stream in page.Contents)
        {
            // Pages may share streams, and compressed data can be far larger than the file.
            if (!_decoded.TryGetValue(stream, out var data) && _decodedLength < CosLimits.MaxDecodedDocumentLength)
            {
                Document.TryDecodeStream(stream, out data, out _);
                _decoded.Add(stream, data);
                _decodedLength += data.Length;
            }

            if (_contentLength + data.Length > CosLimits.MaxDecodedDocumentLength)
            {
                break;
            }

            _contentLength += data.Length;
            content.Write(data.Span);
            content.WriteByte((byte)'\n');
        }

        return content.ToArray();
    }

    /// <summary>
    /// The explicit destination of a destination value, which may be one, or a name or string that stands for one.
    /// It holds the page reference and the values of the view, nothing that could lead further.
    /// </summary>
    internal CosArray? Destination(CosObject value)
    {
        var resolved = Document.Resolve(value);
        var key = resolved switch
        {
            CosName name => Convert.ToHexString(name.Bytes),
            CosString text => Convert.ToHexString(text.Bytes.Span),
            _ => null,
        };
        if (key is not null)
        {
            _names ??= ReadNames();
            resolved = _names.TryGetValue(key, out var named) ? Document.Resolve(named) : CosNull.Instance;
        }

        if (resolved is CosDictionary dictionary)
        {
            resolved = Value(dictionary, "D");
        }

        return resolved is CosArray { Count: > 0 } array
            ? new CosArray(array.Skip(1).Take(5).Select(View).Prepend(array[0]))
            : null;

        CosObject View(CosObject item) => Document.Resolve(item) is var view and (CosName or CosInteger or CosReal)
            ? view
            : CosNull.Instance;
    }

    /// <summary>The XMP metadata of the catalog, or <c>null</c> if there is none that can be read.</summary>
    internal XmpProperties? Metadata() =>
        Value(Document.Root, "Metadata") is CosStream stream && Document.TryDecodeStream(stream, out var data, out _)
            ? XmpProperties.Read(data)
            : null;

    /// <summary>
    /// The file specifications of the <c>/EmbeddedFiles</c> name tree and of the catalog's <c>/AF</c>, as they are
    /// referenced. A file in both is listed twice.
    /// </summary>
    internal IEnumerable<CosObject> EmbeddedFiles()
    {
        foreach (var item in Value(Document.Root, "AF") as CosArray ?? [])
        {
            yield return item;
        }

        foreach (var (_, value) in EmbeddedFileNames())
        {
            yield return value;
        }
    }

    /// <summary>The entries of the <c>/EmbeddedFiles</c> name tree.</summary>
    internal IEnumerable<(CosString Name, CosObject Value)> EmbeddedFileNames() =>
        Dictionary(Document.Root, "Names") is { } trees && trees.TryGetValue("EmbeddedFiles", out var root)
            ? NameTree(root)
            : [];

    /// <summary>The name of a file specification: <c>/UF</c>, else <c>/F</c>.</summary>
    internal string? FileName(CosObject specification) =>
        Document.Resolve(specification) is CosDictionary dictionary
        && (Value(dictionary, "UF") as CosString ?? Value(dictionary, "F") as CosString) is { } name
            ? PdfTextString.Decode(name)
            : null;

    // Both places for named destinations: the /Dests dictionary of PDF 1.1 and the /Dests name tree.
    private Dictionary<string, CosObject> ReadNames()
    {
        var names = new Dictionary<string, CosObject>(StringComparer.Ordinal);
        if (Dictionary(Document.Root, "Dests") is { } direct)
        {
            foreach (var (name, value) in direct)
            {
                names.TryAdd(Convert.ToHexString(name.Bytes), value);
            }
        }

        if (Dictionary(Document.Root, "Names") is { } trees && trees.TryGetValue("Dests", out var root))
        {
            foreach (var (name, value) in NameTree(root))
            {
                names.TryAdd(Convert.ToHexString(name.Bytes.Span), value);
            }
        }

        return names;
    }

    // The entries of a name tree, level by level. Cycles are skipped and the size is bounded.
    private IEnumerable<(CosString Name, CosObject Value)> NameTree(CosObject root)
    {
        var pending = new Queue<CosObject>();
        pending.Enqueue(root);
        var visited = new HashSet<CosIndirectReference>();
        var budget = CosLimits.MaxEntries;
        while (budget > 0 && pending.TryDequeue(out var next))
        {
            if ((next is CosIndirectReference reference && !visited.Add(reference))
                || Document.Resolve(next) is not CosDictionary node)
            {
                continue;
            }

            if (Value(node, "Names") is CosArray pairs)
            {
                budget -= pairs.Count;
                for (var i = 0; i + 1 < pairs.Count; i += 2)
                {
                    if (Document.Resolve(pairs[i]) is CosString name)
                    {
                        yield return (name, pairs[i + 1]);
                    }
                }
            }

            if (Value(node, "Kids") is CosArray kids)
            {
                budget -= kids.Count;
                foreach (var kid in kids)
                {
                    pending.Enqueue(kid);
                }
            }
        }
    }
}
