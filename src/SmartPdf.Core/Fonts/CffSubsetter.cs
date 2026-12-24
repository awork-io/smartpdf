using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace SmartPdf.Core.Fonts;

/// <summary>
/// Writes the <c>CFF </c> table for a PDF <c>CIDFontType0</c>: a retained-GID subset that is always CID-keyed
/// (<c>Adobe-Identity-0</c>) with <c>CID = GID</c>, so the character codes in content streams select the right
/// glyphs whatever the source font is. Unused outlines become a bare <c>endchar</c>.
/// </summary>
internal static class CffSubsetter
{
    private const int StandardStringCount = 391;

    // Top DICT and Private DICT operators (Adobe Technical Note #5176).
    private const int UniqueIdOperator = 13, XuidOperator = 14, CharsetOperator = 15, EncodingOperator = 16,
        CharStringsOperator = 17, PrivateOperator = 18, SubrsOperator = 19, UidBaseOperator = 1235,
        RosOperator = 1230, CidCountOperator = 1234, FdArrayOperator = 1236, FdSelectOperator = 1237;

    private static readonly byte[] Endchar = [14];

    /// <summary>Returns the subset CFF program.</summary>
    /// <param name="cff">The full font.</param>
    /// <param name="glyphIds">Glyphs to keep. <c>.notdef</c> is added.</param>
    /// <param name="name">The CIDFont name, printable ASCII.</param>
    internal static byte[] Subset(CffFont cff, IEnumerable<ushort> glyphIds, string name)
    {
        var glyphCount = cff.CharStrings.Count;
        var (charStrings, usedFontDicts) = CharStrings(cff, glyphIds);
        ReadOnlyMemory<byte>[] privates =
            [.. cff.FontDicts.Select((fontDict, i) => (ReadOnlyMemory<byte>)Private(fontDict, usedFontDicts[i]))];
        var privateSizes = cff.FontDicts.Select((fontDict, i) => privates[i].Length - SubrsLength(fontDict, usedFontDicts[i])).ToArray();

        var header = new byte[] { 1, 0, 4, 4 };
        var names = Index([Encoding.ASCII.GetBytes(name)]);
        ReadOnlyMemory<byte>[] strings =
        [
            .. Enumerable.Range(0, cff.Strings.Count).Select(i => cff.Strings[i]),
            "Adobe"u8.ToArray(),
            "Identity"u8.ToArray(),
        ];
        var stringIndex = Index(strings);
        var charset = Charset(glyphCount);
        var fdSelect = FontDictSelect(cff);
        var charStringIndex = Index(charStrings);

        // Offsets have a fixed width, so a first pass with zeros gives the final sizes.
        var topDictLength = Index([TopDict(cff, strings.Length, 0, 0, 0, 0)]).Length;
        var charsetAt = header.Length + names.Length + topDictLength + stringIndex.Length + cff.GlobalSubrs.Data.Length;
        var fdSelectAt = charsetAt + charset.Length;
        var charStringsAt = fdSelectAt + fdSelect.Length;
        var fdArrayAt = charStringsAt + charStringIndex.Length;
        var privateAt = fdArrayAt + FontDictArray(cff, privates, privateSizes, 0).Length;

        var output = new ArrayBufferWriter<byte>();
        output.Write(header);
        output.Write(names);
        output.Write(Index([TopDict(cff, strings.Length, charsetAt, fdSelectAt, charStringsAt, fdArrayAt)]));
        output.Write(stringIndex);
        output.Write(cff.GlobalSubrs.Data.Span);
        output.Write(charset);
        output.Write(fdSelect);
        output.Write(charStringIndex);
        output.Write(FontDictArray(cff, privates, privateSizes, privateAt));
        foreach (var block in privates)
        {
            output.Write(block.Span);
        }

        return output.WrittenSpan.ToArray();
    }

    private static (ReadOnlyMemory<byte>[] CharStrings, bool[] UsedFontDicts) CharStrings(CffFont cff, IEnumerable<ushort> glyphIds)
    {
        var charStrings = new ReadOnlyMemory<byte>[cff.CharStrings.Count];
        Array.Fill(charStrings, Endchar);
        var usedFontDicts = new bool[cff.FontDicts.Count];
        foreach (var glyph in glyphIds.Prepend((ushort)0))
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(glyph, charStrings.Length, nameof(glyphIds));
            charStrings[glyph] = cff.CharStrings[glyph];
            usedFontDicts[cff.FontDictOf(glyph)] = true;
        }

        return (charStrings, usedFontDicts);
    }

    // The Private DICT followed by its local subroutines, which only used Font DICTs keep.
    private static byte[] Private(CffFontDict fontDict, bool used)
    {
        var output = new ArrayBufferWriter<byte>();
        foreach (var entry in fontDict.Private.Entries)
        {
            if (entry.Operator != SubrsOperator)
            {
                CffDict.Write(output, entry);
            }
        }

        if (SubrsLength(fontDict, used) > 0)
        {
            // Five bytes of offset and one of operator: the subroutines start right after this entry.
            CffDict.Write(output, SubrsOperator, output.WrittenCount + 6);
            output.Write(fontDict.LocalSubrs.Data.Span);
        }

        return output.WrittenSpan.ToArray();
    }

    private static int SubrsLength(CffFontDict fontDict, bool used) =>
        used && fontDict.LocalSubrs.Count > 0 ? fontDict.LocalSubrs.Data.Length : 0;

    private static byte[] TopDict(CffFont cff, int stringCount, int charsetAt, int fdSelectAt, int charStringsAt, int fdArrayAt)
    {
        var output = new ArrayBufferWriter<byte>();

        // ROS comes first: it marks the font as CID-keyed. The two strings were appended last.
        var adobe = StandardStringCount + stringCount - 2;
        CffDict.Write(output, RosOperator, adobe, adobe + 1, 0);
        CffDict.Write(output, CidCountOperator, cff.CharStrings.Count);
        foreach (var entry in cff.TopDict.Entries)
        {
            // Offsets and CID operators are written anew; unique IDs would no longer describe the font.
            if (entry.Operator is not (UniqueIdOperator or XuidOperator or CharsetOperator or EncodingOperator
                or CharStringsOperator or PrivateOperator or UidBaseOperator or RosOperator or CidCountOperator
                or FdArrayOperator or FdSelectOperator))
            {
                CffDict.Write(output, entry);
            }
        }

        CffDict.Write(output, CharsetOperator, charsetAt);
        CffDict.Write(output, FdSelectOperator, fdSelectAt);
        CffDict.Write(output, CharStringsOperator, charStringsAt);
        CffDict.Write(output, FdArrayOperator, fdArrayAt);
        return output.WrittenSpan.ToArray();
    }

    private static byte[] FontDictArray(CffFont cff, ReadOnlyMemory<byte>[] privates, int[] privateSizes, int privateAt)
    {
        var fontDicts = new ReadOnlyMemory<byte>[privates.Length];
        var offset = privateAt;
        for (var i = 0; i < fontDicts.Length; i++)
        {
            var output = new ArrayBufferWriter<byte>();
            foreach (var entry in cff.FontDicts[i].Entries.Entries)
            {
                if (entry.Operator != PrivateOperator)
                {
                    CffDict.Write(output, entry);
                }
            }

            CffDict.Write(output, PrivateOperator, privateSizes[i], offset);
            fontDicts[i] = output.WrittenSpan.ToArray();
            offset += privates[i].Length;
        }

        return Index(fontDicts);
    }

    // Format 2 with one range: glyph n has CID n. Glyph 0 is implicit.
    private static byte[] Charset(int glyphCount)
    {
        if (glyphCount == 1)
        {
            return [2];
        }

        byte[] charset = [2, 0, 1, 0, 0];
        BinaryPrimitives.WriteUInt16BigEndian(charset.AsSpan(3), (ushort)(glyphCount - 2));
        return charset;
    }

    // Format 3: ranges of glyphs that share a Font DICT, then the glyph count.
    private static byte[] FontDictSelect(CffFont cff)
    {
        var output = new List<byte> { 3, 0, 0 };
        var ranges = 0;
        for (var glyph = 0; glyph < cff.CharStrings.Count; glyph++)
        {
            if (glyph == 0 || cff.FontDictOf(glyph) != cff.FontDictOf(glyph - 1))
            {
                output.AddRange([(byte)(glyph >> 8), (byte)glyph, (byte)cff.FontDictOf(glyph)]);
                ranges++;
            }
        }

        output.AddRange([(byte)(cff.CharStrings.Count >> 8), (byte)cff.CharStrings.Count]);
        output[1] = (byte)(ranges >> 8);
        output[2] = (byte)ranges;
        return [.. output];
    }

    private static byte[] Index(IReadOnlyList<ReadOnlyMemory<byte>> items)
    {
        var output = new ArrayBufferWriter<byte>();
        CffIndex.Write(output, items);
        return output.WrittenSpan.ToArray();
    }
}
