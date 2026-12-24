using SmartPdf.Core.Cos;

namespace SmartPdf.Signatures;

/// <summary>
/// Looks up objects of a <see cref="CosRevision"/> through its cross-reference tables.
/// </summary>
internal sealed class PdfRevisionReader
{
    private readonly ReadOnlyMemory<byte> _bytes;
    private readonly Dictionary<int, int> _offsets = [];

    internal PdfRevisionReader(CosRevision revision)
    {
        _bytes = revision.Bytes;
        var span = _bytes.Span;
        var parser = new CosParser(span, span.LastIndexOf("startxref"u8));
        parser.Expect("startxref"u8);

        // Newest table first, so the first entry found for a number wins.
        CosDictionary? newest = null;
        long? previous = parser.ReadInteger();
        while (previous is { } offset)
        {
            var trailer = ReadCrossReferenceSection(checked((int)offset));
            newest ??= trailer;
            previous = trailer.TryGetValue("Prev", out var value) ? ((CosInteger)value).Value : null;
        }

        Trailer = newest!;
    }

    /// <summary>Gets the trailer of the newest revision.</summary>
    internal CosDictionary Trailer { get; }

    /// <summary>Gets a fresh copy of an indirect object, or <paramref name="value"/> itself when it is direct.</summary>
    internal CosObject Resolve(CosObject value)
    {
        if (value is not CosIndirectReference reference)
        {
            return value;
        }

        var parser = new CosParser(_bytes.Span, _offsets[reference.ObjectNumber]);
        parser.ReadInteger();
        parser.ReadInteger();
        parser.Expect("obj"u8);
        return parser.ReadValue();
    }

    private CosDictionary ReadCrossReferenceSection(int offset)
    {
        var parser = new CosParser(_bytes.Span, offset);
        parser.Expect("xref"u8);
        while (!parser.TryRead("trailer"u8))
        {
            var number = checked((int)parser.ReadInteger());
            var count = parser.ReadInteger();
            for (var i = 0; i < count; i++, number++)
            {
                var entryOffset = checked((int)parser.ReadInteger());
                parser.ReadInteger();
                if (parser.TryRead("n"u8))
                {
                    _offsets.TryAdd(number, entryOffset);
                }
                else
                {
                    parser.Expect("f"u8);
                }
            }
        }

        return (CosDictionary)parser.ReadValue();
    }
}
