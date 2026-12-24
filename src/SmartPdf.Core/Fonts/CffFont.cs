namespace SmartPdf.Core.Fonts;

/// <summary>
/// The parts of a <c>CFF </c> table that embedding needs. Name-keyed and CID-keyed fonts are read into the same
/// shape: a Font DICT per glyph. Charstrings are not interpreted.
/// </summary>
internal sealed class CffFont
{
    // Top DICT and Private DICT operators (Adobe Technical Note #5176).
    private const int CharStringsOperator = 17, PrivateOperator = 18, SubrsOperator = 19, CharstringTypeOperator = 1206,
        SyntheticBaseOperator = 1220, RosOperator = 1230, FdArrayOperator = 1236, FdSelectOperator = 1237;

    private const int StandardStringCount = 391;

    private readonly byte[] _fontDictOfGlyph;

    private CffFont(CffDict topDict, CffIndex strings, CffIndex globalSubrs, CffIndex charStrings, CffFontDict[] fontDicts, byte[] fontDictOfGlyph)
    {
        TopDict = topDict;
        Strings = strings;
        GlobalSubrs = globalSubrs;
        CharStrings = charStrings;
        FontDicts = fontDicts;
        _fontDictOfGlyph = fontDictOfGlyph;
    }

    internal CffDict TopDict { get; }

    internal CffIndex Strings { get; }

    internal CffIndex GlobalSubrs { get; }

    internal CffIndex CharStrings { get; }

    internal IReadOnlyList<CffFontDict> FontDicts { get; }

    /// <summary>Gets the index into <see cref="FontDicts"/> used by a glyph.</summary>
    internal int FontDictOf(int glyphId) => _fontDictOfGlyph[glyphId];

    internal static CffFont Parse(ReadOnlyMemory<byte> table, int glyphCount)
    {
        var header = FontData.Slice(table, 0, 4, "CFF header");
        if (header.Span[0] != 1)
        {
            throw new InvalidDataException($"CFF version {header.Span[0]} is not supported.");
        }

        var names = CffIndex.Read(table, header.Span[2]);
        var topDicts = CffIndex.Read(table, header.Span[2] + names.Data.Length);
        if (topDicts.Count == 0)
        {
            throw new InvalidDataException("The 'CFF ' table has no font.");
        }

        var stringsAt = header.Span[2] + names.Data.Length + topDicts.Data.Length;
        var strings = CffIndex.Read(table, stringsAt);
        var globalSubrs = CffIndex.Read(table, stringsAt + strings.Data.Length);

        // Embedding adds two strings, and string IDs end at 64999.
        if (strings.Count > 65000 - StandardStringCount - 2)
        {
            throw new InvalidDataException("The 'CFF ' table has too many strings.");
        }

        var topDict = CffDict.Parse(topDicts[0]);
        if (topDict.TryGetIntegers(CharstringTypeOperator, 1, out var type) && type[0] != 2)
        {
            throw new InvalidDataException("Only Type 2 charstrings are supported.");
        }

        if (topDict.TryGetIntegers(SyntheticBaseOperator, 1, out _))
        {
            throw new InvalidDataException("Synthetic CFF fonts are not supported.");
        }

        if (!topDict.TryGetIntegers(CharStringsOperator, 1, out var charStringsAt))
        {
            throw new InvalidDataException("The 'CFF ' table has no charstrings.");
        }

        var charStrings = CffIndex.Read(table, charStringsAt[0]);
        if (charStrings.Count != glyphCount)
        {
            throw new InvalidDataException($"The 'CFF ' table has {charStrings.Count} glyphs, the font declares {glyphCount}.");
        }

        CffFontDict[] fontDicts;
        var fontDictOfGlyph = new byte[glyphCount];
        if (topDict.TryGetIntegers(RosOperator, 3, out _))
        {
            fontDicts = ReadFontDicts(table, topDict);
            ReadFontDictSelect(table, topDict, fontDicts.Length, fontDictOfGlyph);
        }
        else
        {
            fontDicts = [ReadFontDict(table, CffDict.Empty, topDict)];
        }

        return new CffFont(topDict, strings, globalSubrs, charStrings, fontDicts, fontDictOfGlyph);
    }

    private static CffFontDict[] ReadFontDicts(ReadOnlyMemory<byte> table, CffDict topDict)
    {
        if (!topDict.TryGetIntegers(FdArrayOperator, 1, out var position))
        {
            throw new InvalidDataException("The CID-keyed 'CFF ' table has no FDArray.");
        }

        var array = CffIndex.Read(table, position[0]);
        if (array.Count is 0 or > 256)
        {
            throw new InvalidDataException("The CID-keyed 'CFF ' table has an invalid FDArray.");
        }

        var fontDicts = new CffFontDict[array.Count];
        for (var i = 0; i < fontDicts.Length; i++)
        {
            var entries = CffDict.Parse(array[i]);
            fontDicts[i] = ReadFontDict(table, entries, entries);
        }

        return fontDicts;
    }

    // The Private operator is in the Font DICT, or in the Top DICT of a name-keyed font.
    private static CffFontDict ReadFontDict(ReadOnlyMemory<byte> table, CffDict entries, CffDict owner)
    {
        if (!owner.TryGetIntegers(PrivateOperator, 2, out var location))
        {
            return new CffFontDict(entries, CffDict.Empty, default);
        }

        var (size, offset) = (location[0], location[1]);
        var privateDict = CffDict.Parse(FontData.Slice(table, offset, size, "CFF Private DICT"));
        var subrs = privateDict.TryGetIntegers(SubrsOperator, 1, out var relative)
            ? CffIndex.Read(table, (long)offset + relative[0])
            : default;
        return new CffFontDict(entries, privateDict, subrs);
    }

    private static void ReadFontDictSelect(ReadOnlyMemory<byte> table, CffDict topDict, int fontDicts, byte[] result)
    {
        if (!topDict.TryGetIntegers(FdSelectOperator, 1, out var position))
        {
            throw new InvalidDataException("The CID-keyed 'CFF ' table has no FDSelect.");
        }

        var format = FontData.Slice(table, position[0], 1, "CFF FDSelect").Span[0];
        if (format == 0)
        {
            FontData.Slice(table, position[0] + 1L, result.Length, "CFF FDSelect").Span.CopyTo(result);
        }
        else if (format == 3)
        {
            var count = FontData.UInt16(FontData.Slice(table, position[0] + 1L, 2, "CFF FDSelect"), 0);
            var ranges = FontData.Slice(table, position[0] + 3L, (3L * count) + 2, "CFF FDSelect");
            var next = 0;
            for (var i = 0; i < count; i++)
            {
                var first = FontData.UInt16(ranges, 3 * i);
                var end = FontData.UInt16(ranges, 3 * (i + 1));
                if (first != next || end <= first || end > result.Length)
                {
                    throw new InvalidDataException("The CFF FDSelect ranges are invalid.");
                }

                result.AsSpan(first, end - first).Fill(ranges.Span[(3 * i) + 2]);
                next = end;
            }

            if (next != result.Length)
            {
                throw new InvalidDataException("The CFF FDSelect does not cover every glyph.");
            }
        }
        else
        {
            throw new InvalidDataException($"CFF FDSelect format {format} is not supported.");
        }

        if (result.AsSpan().ContainsAnyExceptInRange((byte)0, (byte)(fontDicts - 1)))
        {
            throw new InvalidDataException("The CFF FDSelect refers to a missing Font DICT.");
        }
    }
}
