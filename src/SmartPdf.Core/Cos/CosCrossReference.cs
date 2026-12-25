namespace SmartPdf.Core.Cos;

/// <summary>
/// The merged cross-reference data of all revisions (ISO 32000 §7.5.4 to §7.5.8). Newer sections are read
/// first, so the first entry of a number wins.
/// </summary>
internal sealed class CosCrossReference
{
    // startxref sits right before %%EOF; some tools append a little after it.
    private const int TailLength = 2048;

    private readonly ReadOnlyMemory<byte> _data;
    private readonly int _maxDecodedLength;
    private readonly Dictionary<int, CosXRefEntry> _entries = [];
    private int _entryCount;

    private CosCrossReference(ReadOnlyMemory<byte> data, int maxDecodedLength)
    {
        _data = data;
        _maxDecodedLength = maxDecodedLength;
    }

    internal IReadOnlyDictionary<int, CosXRefEntry> Entries => _entries;

    /// <summary>Gets the trailer of the newest revision.</summary>
    internal CosDictionary Trailer { get; private set; } = [];

    internal bool IsEncrypted { get; private set; }

    /// <summary>Gets how many bytes the cross-reference streams decompressed to.</summary>
    internal int DecodedLength { get; private set; }

    /// <param name="data">The file, starting at its header.</param>
    /// <param name="maxDecodedLength">Decompression budget of the document.</param>
    internal static CosCrossReference Read(ReadOnlyMemory<byte> data, int maxDecodedLength)
    {
        var tail = Math.Max(0, data.Length - TailLength);
        var found = data.Span[tail..].LastIndexOf("startxref"u8);
        if (found < 0)
        {
            throw new CosFormatException("No 'startxref' near the end of the file; it may be truncated.");
        }

        var parser = new CosParser(data.Span, tail + found);
        parser.Expect("startxref"u8);

        var reference = new CosCrossReference(data, maxDecodedLength);
        reference.ReadSections(parser.ReadInteger());
        return reference;
    }

    private void ReadSections(long newest)
    {
        var visited = new HashSet<long>();
        var visitedHidden = new HashSet<long>();
        long? next = newest;
        while (next is { } offset)
        {
            if (!visited.Add(offset))
            {
                throw new CosFormatException("The cross-reference sections form a cycle.");
            }

            if (visited.Count > CosLimits.MaxCrossReferenceSections)
            {
                throw new CosFormatException(
                    $"The file has more than {CosLimits.MaxCrossReferenceSections} cross-reference sections.");
            }

            var (trailer, entries) = ReadSection(offset);

            // Hybrid files (§7.5.8.4) list compressed objects as free in the table and give their place in a stream.
            List<(int Number, CosXRefEntry Entry)> hidden = [];
            if (trailer.TryGetValue("XRefStm", out var value)
                && value is CosInteger stream
                && visitedHidden.Add(stream.Value))
            {
                hidden = ReadStreamSection(Offset(stream.Value)).Entries;
            }

            Merge(entries, hidden);
            if (visited.Count == 1)
            {
                Trailer = trailer;
            }

            IsEncrypted |= trailer.ContainsKey("Encrypt");
            next = trailer.TryGetValue("Prev", out var previous)
                ? (previous as CosInteger)?.Value ?? throw new CosFormatException("A cross-reference /Prev is not an integer.")
                : null;
        }
    }

    private void Merge(List<(int Number, CosXRefEntry Entry)> entries, List<(int Number, CosXRefEntry Entry)> hidden)
    {
        var hiddenNumbers = hidden.Select(static h => h.Number).ToHashSet();
        foreach (var (number, entry) in entries)
        {
            if (entry.Type != CosXRefEntryType.Free || !hiddenNumbers.Contains(number))
            {
                _entries.TryAdd(number, entry);
            }
        }

        foreach (var (number, entry) in hidden)
        {
            _entries.TryAdd(number, entry);
        }
    }

    private (CosDictionary Trailer, List<(int Number, CosXRefEntry Entry)> Entries) ReadSection(long offset)
    {
        var at = Offset(offset);
        var parser = new CosParser(_data.Span, at);
        return parser.TryRead("xref"u8) ? ReadTableSection(at) : ReadStreamSection(at);
    }

    private int Offset(long offset) => offset >= 0 && offset < _data.Length
        ? (int)offset
        : throw new CosFormatException($"The cross-reference offset {offset} is outside the file.");

    private (CosDictionary Trailer, List<(int Number, CosXRefEntry Entry)> Entries) ReadTableSection(int offset)
    {
        try
        {
            var parser = new CosParser(_data.Span, offset);
            parser.Expect("xref"u8);
            var entries = new List<(int, CosXRefEntry)>();
            while (!parser.TryRead("trailer"u8))
            {
                var first = parser.ReadInteger();
                var count = parser.ReadInteger();
                ThrowIfImpossible(first, count);
                for (var i = 0; i < count; i++)
                {
                    var position = parser.ReadInteger();
                    var generation = parser.ReadInteger();
                    var inUse = parser.TryRead("n"u8);
                    if (!inUse)
                    {
                        parser.Expect("f"u8);
                    }

                    CountEntry();

                    // Some writers mark missing objects as in use at offset 0.
                    var type = inUse && position > 0 ? CosXRefEntryType.Offset : CosXRefEntryType.Free;
                    entries.Add(((int)(first + i), new CosXRefEntry(type, position, generation)));
                }
            }

            var trailer = parser.ReadValue() as CosDictionary
                ?? throw new CosFormatException("The trailer is not a dictionary.");
            return (trailer, entries);
        }
        catch (CosFormatException e)
        {
            throw new CosFormatException($"Invalid cross-reference table at byte {offset}: {e.Message}");
        }
    }

    private (CosDictionary Trailer, List<(int Number, CosXRefEntry Entry)> Entries) ReadStreamSection(int offset)
    {
        try
        {
            // Everything in a cross-reference stream dictionary is direct, so nothing needs resolving.
            var stream = CosIndirectObject.Read(_data, offset, static value => value).Value as CosStream;
            if (stream is null || !stream.Dictionary.TryGetValue("Type", out var type) || !new CosName("XRef").Equals(type))
            {
                throw new CosFormatException("There is neither a table nor a cross-reference stream.");
            }

            var entries = ReadStreamEntries(stream);
            var trailer = new CosDictionary();
            foreach (var (key, value) in stream.Dictionary)
            {
                if (key.ToString() is not ("Type" or "W" or "Index" or "Length" or "Filter" or "DecodeParms" or "DL"))
                {
                    trailer[key] = value;
                }
            }

            return (trailer, entries);
        }
        catch (CosFormatException e)
        {
            throw new CosFormatException($"Invalid cross-reference stream at byte {offset}: {e.Message}");
        }
    }

    private List<(int Number, CosXRefEntry Entry)> ReadStreamEntries(CosStream stream)
    {
        var widths = Integers(stream.Dictionary, "W");
        if (widths is not { Count: 3 } || widths.Any(static w => w is < 0 or > 8) || widths.Sum() == 0)
        {
            throw new CosFormatException("/W needs three field widths from 0 to 8.");
        }

        var index = stream.Dictionary.ContainsKey("Index") ? Integers(stream.Dictionary, "Index") : null;
        if (index is null)
        {
            index = stream.Dictionary.TryGetValue("Size", out var size) && size is CosInteger count
                ? [0, count.Value]
                : throw new CosFormatException("/Size is missing.");
        }

        if (index.Count % 2 != 0)
        {
            throw new CosFormatException("/Index needs pairs of integers.");
        }

        var limit = Math.Min(CosLimits.MaxDecodedStreamLength, _maxDecodedLength - DecodedLength);
        var data = CosStreamDecoder.Decode(stream, static value => value, limit).Span;
        DecodedLength += data.Length;

        var rowLength = (int)widths.Sum();
        var entries = new List<(int, CosXRefEntry)>();
        var at = 0;
        for (var pair = 0; pair < index.Count; pair += 2)
        {
            var first = index[pair];
            var count = index[pair + 1];
            ThrowIfImpossible(first, count);
            for (var i = 0; i < count; i++, at += rowLength)
            {
                if (at > data.Length - rowLength)
                {
                    throw new CosFormatException("The data is shorter than /Index says.");
                }

                CountEntry();
                var row = data.Slice(at, rowLength);
                var type = widths[0] == 0 ? 1 : Field(ref row, (int)widths[0]);
                var position = Field(ref row, (int)widths[1]);
                var last = Field(ref row, (int)widths[2]);

                // Unknown types are references to null (§7.5.8.3).
                var kind = type switch
                {
                    1 when position > 0 => CosXRefEntryType.Offset,
                    2 => CosXRefEntryType.Compressed,
                    _ => CosXRefEntryType.Free,
                };
                entries.Add(((int)(first + i), new CosXRefEntry(kind, position, last)));
            }
        }

        return entries;
    }

    // Big-endian; a value beyond Int64 is clamped and then fails as an offset or a number.
    private static long Field(ref ReadOnlySpan<byte> row, int width)
    {
        ulong value = 0;
        foreach (var b in row[..width])
        {
            value = (value << 8) | b;
        }

        row = row[width..];
        return value > long.MaxValue ? long.MaxValue : (long)value;
    }

    private static List<long>? Integers(CosDictionary dictionary, string key) =>
        dictionary.TryGetValue(key, out var value) && value is CosArray array && array.All(static item => item is CosInteger)
            ? [.. array.Select(static item => ((CosInteger)item).Value)]
            : null;

    private static void ThrowIfImpossible(long first, long count)
    {
        const long Numbers = CosIndirectReference.MaxObjectNumber + 1L;
        if (first < 0 || count < 0 || first > Numbers || count > Numbers - first)
        {
            throw new CosFormatException($"The subsection '{first} {count}' is beyond the largest object number.");
        }
    }

    private void CountEntry()
    {
        if (++_entryCount > CosLimits.MaxEntries)
        {
            throw new CosFormatException($"The file has more than {CosLimits.MaxEntries} cross-reference entries.");
        }
    }
}
