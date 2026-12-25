namespace SmartPdf.Core.Cos;

/// <summary>
/// Loads indirect objects on demand and keeps them. Safe to call from several threads.
/// </summary>
internal sealed class CosObjectStore(
    ReadOnlyMemory<byte> data,
    IReadOnlyDictionary<int, CosXRefEntry> entries,
    int maxDecodedLength)
{
    private readonly Dictionary<int, CosObject> _objects = [];
    private readonly Dictionary<int, CosObjectStream> _streams = [];
    private readonly HashSet<int> _loading = [];
    private readonly Lock _lock = new();
    private long _parsedLength;
    private int _decodedLength;

    /// <summary>
    /// Gets an object. A free or unknown number is <c>null</c> (§7.3.10); an unreadable object throws.
    /// </summary>
    internal CosObject Load(CosIndirectReference reference)
    {
        var number = reference.ObjectNumber;
        if (!entries.TryGetValue(number, out var entry)
            || entry.Type == CosXRefEntryType.Free
            || reference.Generation != (entry.Type == CosXRefEntryType.Offset ? entry.Index : 0))
        {
            return CosNull.Instance;
        }

        lock (_lock)
        {
            if (_objects.TryGetValue(number, out var cached))
            {
                return cached;
            }

            // Loading can load more, for an indirect /Length or an object stream. Both the depth and a cycle end here.
            if (_loading.Count >= CosLimits.MaxLoadDepth || !_loading.Add(number))
            {
                throw new CosFormatException($"Object {number} depends on itself or on too many other objects.");
            }

            try
            {
                var value = entry.Type == CosXRefEntryType.Offset
                    ? LoadFromFile(reference, entry.Position)
                    : LoadFromObjectStream(number, entry);
                _objects[number] = value;
                return value;
            }
            finally
            {
                _loading.Remove(number);
            }
        }
    }

    /// <summary>Follows references; an unreadable object throws.</summary>
    internal CosObject LoadResolved(CosObject value)
    {
        for (var i = 0; value is CosIndirectReference reference; i++)
        {
            if (i == CosLimits.MaxReferenceChain)
            {
                throw new CosFormatException($"The references starting at {reference} form a cycle.");
            }

            value = Load(reference);
        }

        return value;
    }

    private CosObject LoadFromFile(CosIndirectReference reference, long offset)
    {
        if (offset < 0 || offset >= data.Length)
        {
            throw new CosFormatException($"Object {reference.ObjectNumber} is outside the file.");
        }

        var definition = CosIndirectObject.Read(data, (int)offset, LoadResolved);
        if (!definition.Reference.Equals(reference))
        {
            throw new CosFormatException($"Byte {offset} holds object {definition.Reference}, not {reference}.");
        }

        // Stream data is sliced, not parsed.
        var sliced = definition.Value is CosStream stream ? stream.Data.Length : 0;
        CountParsed(definition.End - (int)offset - sliced);
        return definition.Value;
    }

    private CosObject LoadFromObjectStream(int number, CosXRefEntry entry)
    {
        var visited = new HashSet<long>();
        long containerNumber = entry.Position;
        while (visited.Count < CosLimits.MaxDepth && visited.Add(containerNumber))
        {
            var container = LoadObjectStream(containerNumber);
            if (container.TryGet(number, entry.Index, out var bytes))
            {
                var parser = new CosParser(bytes.Span);
                var value = parser.ReadValue();
                CountParsed(parser.Position);
                return value;
            }

            // The cross-reference names the holding stream; /Extends is only searched when it is wrong.
            if (container.Extends is not CosIndirectReference next)
            {
                break;
            }

            containerNumber = next.ObjectNumber;
        }

        throw new CosFormatException($"Object {number} is not in its object stream.");
    }

    private CosObjectStream LoadObjectStream(long number)
    {
        if (number is < 1 or > CosIndirectReference.MaxObjectNumber)
        {
            throw new CosFormatException($"There is no object stream {number}.");
        }

        var key = (int)number;
        if (_streams.TryGetValue(key, out var cached))
        {
            return cached;
        }

        // An object stream is never compressed itself.
        if (!entries.TryGetValue(key, out var entry)
            || entry.Type != CosXRefEntryType.Offset
            || Load(new CosIndirectReference(key)) is not CosStream stream
            || !stream.Dictionary.TryGetValue("Type", out var type)
            || !new CosName("ObjStm").Equals(type))
        {
            throw new CosFormatException($"Object {number} is not an object stream.");
        }

        var limit = Math.Min(CosLimits.MaxDecodedStreamLength, maxDecodedLength - _decodedLength);
        var decoded = CosStreamDecoder.Decode(stream, LoadResolved, limit);
        _decodedLength += decoded.Length;
        var objectStream = CosObjectStream.Read(stream, decoded, LoadResolved);
        _streams[key] = objectStream;
        return objectStream;
    }

    // In a sound file every object is parsed once from its own bytes. Cross-reference entries that point into
    // each other would make the work quadratic.
    private void CountParsed(int length)
    {
        _parsedLength += length;
        if (_parsedLength > (2L * ((long)data.Length + _decodedLength)) + (1 << 20))
        {
            throw new CosFormatException("Objects overlap each other; reading them would take too long.");
        }
    }
}
