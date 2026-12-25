using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Document;

/// <summary>
/// Copies object graphs of one source into a writer under new numbers. Each object is copied once. Referenced
/// objects are queued rather than visited by recursion, so long chains need no stack.
/// </summary>
internal sealed class ObjectCopier(SourceDocument source, CosWriter writer, ICollection<Diagnostic> problems)
{
    private readonly Dictionary<CosIndirectReference, CosObject> _map = [];
    private readonly Dictionary<CosIndirectReference, CosObject> _local = [];
    private readonly Queue<(CosIndirectReference Target, CosObject Value)> _pending = [];
    private readonly Dictionary<CosDictionary, CosIndirectReference> _shared = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Gives what to write instead of a referenced object, or <c>null</c> to copy it.
    /// </summary>
    internal required Func<CosDictionary, CosObject?> Substitute { get; init; }

    /// <summary>Whether references into the structure tree are removed because the tree is not copied.</summary>
    internal bool DropsTags { get; init; }

    internal SourceDocument Source => source;

    /// <summary>Makes a source reference stand for an object the caller writes, or for <see cref="CosNull"/>.</summary>
    internal void Map(CosIndirectReference reference, CosObject target) => _map[reference] = target;

    /// <summary>Like <see cref="Map"/>, but only until <see cref="ClearLocalMap"/>.</summary>
    internal void MapLocally(CosIndirectReference reference, CosIndirectReference target)
    {
        _local[reference] = target;
        _map.TryAdd(reference, target);
    }

    internal void ClearLocalMap() => _local.Clear();

    /// <summary>Reserves a number, within what an operation may write.</summary>
    internal CosIndirectReference Reserve()
    {
        var reference = writer.Reserve();
        return reference.ObjectNumber <= CosLimits.MaxEntries && writer.Length <= CosLimits.MaxOutputLength
            ? reference
            : throw new CosFormatException("The result would be too large.");
    }

    /// <summary>A copy of a value of the source, with its references renumbered.</summary>
    internal CosObject Copy(CosObject value) => value switch
    {
        CosIndirectReference reference => Reference(reference),
        CosArray array => new CosArray(array.Select(Copy)),
        CosDictionary dictionary => CopyDictionary(dictionary),
        _ => value,
    };

    /// <summary>Copies a dictionary that pages share into one object.</summary>
    internal CosIndirectReference Shared(CosDictionary dictionary)
    {
        if (!_shared.TryGetValue(dictionary, out var reference))
        {
            reference = Reserve();
            _shared.Add(dictionary, reference);
            _pending.Enqueue((reference, dictionary));
        }

        return reference;
    }

    /// <summary>Writes every object that copies so far refer to.</summary>
    internal void Flush()
    {
        while (_pending.TryDequeue(out var item))
        {
            writer.WriteObject(item.Target, item.Value is CosStream stream ? CopyStream(stream) : Copy(item.Value));
        }
    }

    private CosObject Reference(CosIndirectReference reference)
    {
        if (_local.TryGetValue(reference, out var mapped) || _map.TryGetValue(reference, out mapped))
        {
            return mapped;
        }

        // A page is only copied as a page: the caller maps the ones it writes.
        if (source.PageIndex(reference) is not null)
        {
            return CosNull.Instance;
        }

        if (!source.Document.TryResolve(reference, out var value, out var error))
        {
            problems.Add(OperationProblems.Unreadable(source.Path, error));
        }

        var substitute = value switch
        {
            CosNull => CosNull.Instance,
            CosDictionary dictionary => Substitute(dictionary),
            _ => null,
        };
        if (substitute is null)
        {
            var target = Reserve();
            _pending.Enqueue((target, value));
            substitute = target;
        }

        _map[reference] = substitute;
        return substitute;
    }

    private CosDictionary CopyDictionary(CosDictionary dictionary)
    {
        var goTo = source.Value(dictionary, "S") is CosName action && action.Equals("GoTo");
        var copy = new CosDictionary();
        foreach (var (key, value) in dictionary)
        {
            var name = key.ToString();
            if ((DropsTags && (name is "StructParent" or "StructParents" || (goTo && name is "SD"))))
            {
                continue;
            }

            // A name stands for a destination only in the document that defines it.
            copy[key] = Copy(DropsTags && goTo && name is "D" ? source.Destination(value) ?? value : value);
        }

        return copy;
    }

    // The data keeps its filters. The writer gives the stream its own /Length.
    private CosStream CopyStream(CosStream stream)
    {
        var copy = new CosStream(stream.Data);
        foreach (var (key, value) in stream.Dictionary)
        {
            if (key.ToString() is not "Length")
            {
                copy.Dictionary[key] = Copy(value);
            }
        }

        return copy;
    }
}
