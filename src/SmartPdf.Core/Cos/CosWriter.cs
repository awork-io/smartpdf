using System.Buffers;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace SmartPdf.Core.Cos;

/// <summary>
/// Deterministic PDF serializer: header, indirect objects, cross-reference table and trailer.
/// The file is buffered in memory so that placeholders can be patched.
/// </summary>
public sealed class CosWriter
{
    private const int FileIdLength = 16;

    // Header, one empty final block and the Adler-32 checksum of no bytes (RFC 1950, RFC 1951).
    private static readonly byte[] EmptyZlibStream = [0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01];

    private readonly ArrayBufferWriter<byte> _buffer = new();
    private readonly SortedDictionary<int, (int Offset, int Generation)> _written = [];
    private readonly Dictionary<CosPlaceholder, int> _placeholders = [];
    private readonly ICosObjectTransform? _transform;
    private readonly CosRevision? _previous;
    private int _nextObjectNumber = 1;

    // Set by Finish, and while bytes are being appended so that a failed write cannot be continued.
    private bool _closed;

    /// <summary>Starts a new PDF file.</summary>
    /// <param name="version">Version for the file header.</param>
    /// <param name="transform">Optional per-object transform.</param>
    /// <exception cref="ArgumentException">An encrypting transform was given for a version below PDF 2.0.</exception>
    public CosWriter(PdfVersion version = PdfVersion.Pdf17, ICosObjectTransform? transform = null)
    {
        if (version != PdfVersion.Pdf20 && transform?.EncryptDictionary is not null)
        {
            throw new ArgumentException("Encryption requires PDF 2.0.", nameof(transform));
        }

        _transform = transform;

        // The second line holds four bytes above 127 so that tools treat the file as binary.
        ReadOnlySpan<byte> header = version switch
        {
            PdfVersion.Pdf17 => "%PDF-1.7\n"u8,
            PdfVersion.Pdf20 => "%PDF-2.0\n"u8,
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, "Unknown PDF version."),
        };
        ReadOnlySpan<byte> binaryMarker = [(byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n'];
        _buffer.Write(header);
        _buffer.Write(binaryMarker);
    }

    private CosWriter(CosRevision previous, ICosObjectTransform? transform)
    {
        _previous = previous;
        _transform = transform;
        _nextObjectNumber = previous.Size;
        _buffer.Write(previous.Bytes.Span);
    }

    // Bytes written so far.
    internal int Length => _buffer.WrittenCount;

    /// <summary>
    /// Starts an incremental update. The bytes of <paramref name="previous"/> are kept unchanged.
    /// </summary>
    /// <param name="previous">The revision to update.</param>
    /// <param name="transform">
    /// Optional per-object transform. An encrypted revision needs the same instance that wrote it.
    /// </param>
    /// <exception cref="ArgumentException">The update would mix encrypted and unencrypted objects.</exception>
    public static CosWriter CreateIncrementalUpdate(CosRevision previous, ICosObjectTransform? transform = null)
    {
        ArgumentNullException.ThrowIfNull(previous);
        var mixesEncryption = previous.Transform?.EncryptDictionary is not null
            ? !ReferenceEquals(transform, previous.Transform)
            : transform?.EncryptDictionary is not null;
        if (mixesEncryption)
        {
            throw new ArgumentException(
                "An encrypted file is updated with the transform that wrote it; encryption cannot be added later.",
                nameof(transform));
        }

        return new CosWriter(previous, transform);
    }

    /// <summary>Allocates an object number so that it can be referenced before it is written.</summary>
    public CosIndirectReference Reserve() => new(_nextObjectNumber++);

    /// <summary>Writes a value as a new indirect object.</summary>
    /// <param name="value">The object to write.</param>
    /// <returns>The reference to the new object.</returns>
    public CosIndirectReference WriteObject(CosObject value)
    {
        var reference = Reserve();
        WriteObject(reference, value);
        return reference;
    }

    /// <summary>
    /// Writes an indirect object. In an incremental update, an existing number replaces that object.
    /// </summary>
    /// <param name="reference">The object's number and generation.</param>
    /// <param name="value">The object to write.</param>
    /// <exception cref="InvalidOperationException">
    /// The writer is finished, an earlier write failed, or the object number was already written in this revision.
    /// </exception>
    public void WriteObject(CosIndirectReference reference, CosObject value) => WriteObject(reference, value, _transform);

    private void WriteObject(CosIndirectReference reference, CosObject value, ICosObjectTransform? transform)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(value);
        ThrowIfFinished();
        if (!_written.TryAdd(reference.ObjectNumber, (_buffer.WrittenCount, reference.Generation)))
        {
            throw new InvalidOperationException($"Object {reference.ObjectNumber} was already written.");
        }

        _nextObjectNumber = Math.Max(_nextObjectNumber, reference.ObjectNumber + 1);
        _closed = true;

        var serializer = new CosSerializer(_buffer, transform, reference) { PlaceholderWriter = WritePlaceholder };
        serializer.WriteInteger(reference.ObjectNumber);
        _buffer.Write(" "u8);
        serializer.WriteInteger(reference.Generation);
        _buffer.Write(" obj\n"u8);
        if (value is CosStream stream)
        {
            WriteStream(serializer, reference, stream);
        }
        else
        {
            serializer.Write(value);
        }

        _buffer.Write("\nendobj\n"u8);
        _closed = false;
    }

    /// <summary>
    /// Writes the cross-reference table and trailer. <c>/Size</c> and <c>/Prev</c> are set by the writer,
    /// a content-derived <c>/ID</c> is added when none is given, and an encrypting transform adds
    /// <c>/Encrypt</c>.
    /// </summary>
    /// <param name="trailer">
    /// Trailer entries such as <c>/Root</c> and <c>/Info</c>. An incremental update starts from the previous entries.
    /// </param>
    /// <exception cref="InvalidOperationException">The writer is finished or there is no <c>/Root</c>.</exception>
    public CosRevision Finish(CosDictionary? trailer = null)
    {
        ThrowIfFinished();

        var entries = new CosDictionary();
        Merge(entries, _previous?.Trailer);
        Merge(entries, trailer);
        if (!entries.ContainsKey("Root"))
        {
            throw new InvalidOperationException("The trailer needs a /Root entry.");
        }

        // An update carries /Encrypt over from the previous trailer.
        if (_previous is null && _transform?.EncryptDictionary is { } encrypt)
        {
            var reference = Reserve();
            WriteObject(reference, encrypt, transform: null);
            entries["Encrypt"] = reference;
        }

        if (trailer is null || !trailer.ContainsKey("ID"))
        {
            SetFileId(entries);
        }

        var size = Math.Max(_previous?.Size ?? 1, _written.Count == 0 ? 1 : _written.Keys.Last() + 1);
        var free = FindFreeObjectNumbers(size);
        _closed = true;
        var xrefOffset = _buffer.WrittenCount;
        WriteXRef(free);

        var full = new CosDictionary();
        Merge(full, entries);
        full["Size"] = new CosInteger(size);
        if (_previous is not null)
        {
            full["Prev"] = new CosInteger(_previous.XRefOffset);
        }

        _buffer.Write("trailer\n"u8);
        var serializer = new CosSerializer(_buffer, transform: null, owner: null);
        serializer.Write(full);
        _buffer.Write("\nstartxref\n"u8);
        serializer.WriteInteger(xrefOffset);
        _buffer.Write("\n%%EOF\n"u8);

        return new CosRevision(_buffer.WrittenMemory, xrefOffset, size, entries, free, _transform);
    }

    /// <summary>Gets where a written placeholder is located in the file.</summary>
    /// <param name="placeholder">A placeholder written by this writer.</param>
    public Range GetPlaceholderRange(CosPlaceholder placeholder)
    {
        ArgumentNullException.ThrowIfNull(placeholder);
        return _placeholders.TryGetValue(placeholder, out var offset)
            ? offset..(offset + placeholder.Width)
            : throw new ArgumentException("This writer did not write the placeholder.", nameof(placeholder));
    }

    /// <summary>
    /// Replaces a placeholder's reserved bytes. Allowed before and after <see cref="Finish"/>.
    /// Shorter values are padded with spaces, or with zero digits for hexadecimal placeholders.
    /// </summary>
    /// <param name="placeholder">A placeholder written by this writer.</param>
    /// <param name="value">A direct value that fits in the reserved width.</param>
    /// <exception cref="ArgumentException">The value does not fit or has the wrong type.</exception>
    public void Patch(CosPlaceholder placeholder, CosObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var range = GetPlaceholderRange(placeholder);

        var serialized = new ArrayBufferWriter<byte>(placeholder.Width);
        if (placeholder.IsHexString)
        {
            var text = value as CosString
                ?? throw new ArgumentException("A hexadecimal placeholder takes a string.", nameof(value));
            value = new CosString(text.Bytes, CosStringFormat.Hex);
        }

        new CosSerializer(serialized, transform: null, owner: null).Write(value);
        if (serialized.WrittenCount > placeholder.Width)
        {
            throw new ArgumentException(
                $"The value needs {serialized.WrittenCount} bytes, but only {placeholder.Width} are reserved.",
                nameof(value));
        }

        // Nothing is appended after Finish, so a revision's memory stays on this array and sees the patch.
        var target = MemoryMarshal.AsMemory(_buffer.WrittenMemory).Span[range];
        var content = serialized.WrittenSpan;
        if (placeholder.IsHexString)
        {
            target.Fill((byte)'0');
            content[..^1].CopyTo(target);
            target[^1] = (byte)'>';
        }
        else
        {
            target.Fill((byte)' ');
            content.CopyTo(target);
        }
    }

    private static void Merge(CosDictionary target, CosDictionary? source)
    {
        if (source is null)
        {
            return;
        }

        foreach (var (key, value) in source)
        {
            if (!key.Bytes.SequenceEqual("Size"u8) && !key.Bytes.SequenceEqual("Prev"u8))
            {
                target[key] = value;
            }
        }
    }

    private void WritePlaceholder(CosPlaceholder placeholder)
    {
        if (!_placeholders.TryAdd(placeholder, _buffer.WrittenCount))
        {
            throw new InvalidOperationException("A placeholder can only be written once.");
        }

        var span = _buffer.GetSpan(placeholder.Width)[..placeholder.Width];
        if (placeholder.IsHexString)
        {
            span.Fill((byte)'0');
            span[0] = (byte)'<';
            span[^1] = (byte)'>';
        }
        else
        {
            span.Fill((byte)' ');
            "null"u8.CopyTo(span);
        }

        _buffer.Advance(placeholder.Width);
    }

    private void WriteStream(CosSerializer serializer, CosIndirectReference reference, CosStream stream)
    {
        var dictionary = new CosDictionary();
        foreach (var (key, value) in stream.Dictionary)
        {
            if (!key.Bytes.SequenceEqual("Length"u8))
            {
                dictionary[key] = value;
            }
        }

        var data = stream.Data;
        if (stream.Compression == CosStreamCompression.Flate)
        {
            if (dictionary.ContainsKey("Filter"))
            {
                throw new InvalidOperationException("A Flate-compressed stream cannot also declare its own /Filter.");
            }

            data = Compress(data.Span);
            dictionary["Filter"] = new CosName("FlateDecode");
        }

        if (_transform is not null)
        {
            data = _transform.TransformStreamData(reference, dictionary, data);
        }

        dictionary["Length"] = new CosInteger(data.Length);
        serializer.Write(dictionary);
        _buffer.Write("\nstream\n"u8);
        _buffer.Write(data.Span);
        _buffer.Write("\nendstream"u8);
    }

    private static ReadOnlyMemory<byte> Compress(ReadOnlySpan<byte> data)
    {
        // ZLibStream writes nothing at all for no input, which is not a zlib stream.
        if (data.IsEmpty)
        {
            return EmptyZlibStream;
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return compressed.ToArray();
    }

    // /ID is required in PDF 2.0 and by PDF/A. Deriving it from the content keeps output deterministic.
    private void SetFileId(CosDictionary entries)
    {
        var current = new CosString(Sha256.Hash(_buffer.WrittenSpan).AsMemory(0, FileIdLength), CosStringFormat.Hex);

        // An update keeps the permanent first identifier and changes the second.
        var permanent = _previous is not null && entries.TryGetValue("ID", out var id) && id is CosArray { Count: 2 } pair
            ? pair[0]
            : current;
        entries["ID"] = new CosArray([permanent, current]);
    }

    // Numbers below Size that no revision has written.
    private List<int> FindFreeObjectNumbers(int size)
    {
        IEnumerable<int> candidates = _previous is null
            ? Enumerable.Range(1, size - 1)
            : _previous.FreeObjectNumbers.Concat(Enumerable.Range(_previous.Size, size - _previous.Size));

        return [.. candidates.Where(number => !_written.ContainsKey(number))];
    }

    private void WriteXRef(List<int> free)
    {
        var entries = new SortedDictionary<int, (int Value, int Generation, bool InUse)>();
        foreach (var (number, (offset, generation)) in _written)
        {
            entries.Add(number, (offset, generation, true));
        }

        // Free entries form a linked list that starts at object 0 and ends by pointing back to it.
        // An update repeats the list only when it changes.
        if (_previous is null || !_previous.FreeObjectNumbers.SequenceEqual(free))
        {
            entries.Add(0, (free.Count > 0 ? free[0] : 0, ushort.MaxValue, false));
            for (var i = 0; i < free.Count; i++)
            {
                entries.Add(free[i], (i + 1 < free.Count ? free[i + 1] : 0, 0, false));
            }
        }

        _buffer.Write("xref\n"u8);
        var serializer = new CosSerializer(_buffer, transform: null, owner: null);
        var numbers = entries.Keys.ToArray();
        for (var start = 0; start < numbers.Length;)
        {
            var end = start + 1;
            while (end < numbers.Length && numbers[end] == numbers[end - 1] + 1)
            {
                end++;
            }

            serializer.WriteInteger(numbers[start]);
            _buffer.Write(" "u8);
            serializer.WriteInteger(end - start);
            _buffer.Write("\n"u8);
            for (; start < end; start++)
            {
                WriteXRefEntry(entries[numbers[start]]);
            }
        }
    }

    // Each entry is exactly 20 bytes (ISO 32000 §7.5.4).
    private void WriteXRefEntry((int Value, int Generation, bool InUse) entry)
    {
        var span = _buffer.GetSpan(20)[..20];
        entry.Value.TryFormat(span[..10], out _, "D10", CultureInfo.InvariantCulture);
        span[10] = (byte)' ';
        entry.Generation.TryFormat(span.Slice(11, 5), out _, "D5", CultureInfo.InvariantCulture);
        span[16] = (byte)' ';
        span[17] = (byte)(entry.InUse ? 'n' : 'f');
        span[18] = (byte)'\r';
        span[19] = (byte)'\n';
        _buffer.Advance(20);
    }

    private void ThrowIfFinished()
    {
        if (_closed)
        {
            throw new InvalidOperationException("The writer is finished or an earlier write failed.");
        }
    }
}
