using System.Buffers.Binary;
using System.Text;

namespace SmartPdf.Tests.Fonts;

/// <summary>Builds tiny TrueType fonts for cases the real fixtures do not cover.</summary>
internal sealed class SyntheticFont
{
    /// <summary>Glyph data per glyph ID. Glyph 0 is .notdef.</summary>
    internal List<byte[]> Glyphs { get; } = [SimpleGlyph(0, 0, 500, 700)];

    internal ushort[] Advances { get; set; } = [];

    internal short[] LeftSideBearings { get; set; } = [];

    internal bool LongLoca { get; set; }

    internal byte[] Cmap { get; set; } = CmapTable((3, 1, CmapFormat4((0x41, 0x41, 1))));

    internal Dictionary<string, byte[]> Extra { get; } = [];

    internal HashSet<string> Omit { get; } = [];

    internal uint Version { get; set; } = 0x00010000;

    internal byte[] Build()
    {
        var glyf = new List<byte>();
        var offsets = new List<int> { 0 };
        foreach (var glyph in Glyphs)
        {
            glyf.AddRange(glyph);
            if (glyf.Count % 2 != 0)
            {
                glyf.Add(0);
            }

            offsets.Add(glyf.Count);
        }

        var loca = LongLoca
            ? offsets.SelectMany(static o => U32((uint)o)).ToArray()
            : offsets.SelectMany(static o => U16(o / 2)).ToArray();

        var metricCount = Advances.Length == 0 ? Glyphs.Count : Advances.Length;
        var hmtx = new List<byte>();
        for (var i = 0; i < Glyphs.Count; i++)
        {
            if (i < metricCount)
            {
                hmtx.AddRange(U16(Advances.Length == 0 ? 500 : Advances[i]));
            }

            hmtx.AddRange(U16(i < LeftSideBearings.Length ? LeftSideBearings[i] : 0));
        }

        var head = new byte[54];
        BinaryPrimitives.WriteUInt32BigEndian(head, 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(12), 0x5F0F3CF5);
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(18), 1000);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(40), 500);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(42), 700);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(50), (short)(LongLoca ? 1 : 0));

        var hhea = new byte[36];
        BinaryPrimitives.WriteUInt32BigEndian(hhea, 0x00010000);
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(4), 800);
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(6), -200);
        BinaryPrimitives.WriteUInt16BigEndian(hhea.AsSpan(34), (ushort)metricCount);

        var maxp = new byte[32];
        BinaryPrimitives.WriteUInt32BigEndian(maxp, 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(maxp.AsSpan(4), (ushort)Glyphs.Count);

        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["cmap"] = Cmap,
            ["glyf"] = [.. glyf],
            ["head"] = head,
            ["hhea"] = hhea,
            ["hmtx"] = [.. hmtx],
            ["loca"] = loca,
            ["maxp"] = maxp,
        };
        foreach (var (tag, data) in Extra)
        {
            tables[tag] = data;
        }

        foreach (var tag in Omit)
        {
            tables.Remove(tag);
        }

        var font = new List<byte>();
        font.AddRange(U32(Version));
        font.AddRange(U16(tables.Count));
        font.AddRange(new byte[6]);
        var offset = 12 + (tables.Count * 16);
        var body = new List<byte>();
        foreach (var (tag, data) in tables)
        {
            font.AddRange(Encoding.ASCII.GetBytes(tag));
            font.AddRange(U32(0));
            font.AddRange(U32((uint)(offset + body.Count)));
            font.AddRange(U32((uint)data.Length));
            body.AddRange(data);
            while (body.Count % 4 != 0)
            {
                body.Add(0);
            }
        }

        return [.. font, .. body];
    }

    internal static byte[] SimpleGlyph(short xMin, short yMin, short xMax, short yMax) =>
    [
        .. U16(1), .. U16(xMin), .. U16(yMin), .. U16(xMax), .. U16(yMax),
        .. U16(2), .. U16(0), // one contour with three points, no instructions
        1, 1, 1,
        .. U16(xMin), .. U16(xMax - xMin), .. U16(0),
        .. U16(yMin), .. U16(0), .. U16(yMax - yMin),
    ];

    /// <param name="words">Use 16-bit instead of 8-bit component arguments.</param>
    /// <param name="scaleBytes">0 (none), 2 (scale), 4 (x and y scale) or 8 (2x2 matrix).</param>
    /// <param name="components">Component glyph IDs.</param>
    internal static byte[] CompositeGlyph(bool words, int scaleBytes, params ushort[] components)
    {
        var data = new List<byte> { 0xFF, 0xFF, 0, 0, 0, 0, 1, 0xF4, 2, 0xBC };
        for (var i = 0; i < components.Length; i++)
        {
            var flags = 0x0002; // ARGS_ARE_XY_VALUES
            flags |= words ? 0x0001 : 0;
            flags |= scaleBytes switch { 2 => 0x0008, 4 => 0x0040, 8 => 0x0080, _ => 0 };
            flags |= i + 1 < components.Length ? 0x0020 : 0;
            data.AddRange(U16(flags));
            data.AddRange(U16(components[i]));
            data.AddRange(new byte[(words ? 4 : 2) + scaleBytes]);
        }

        return [.. data];
    }

    internal static byte[] CmapTable(params (int Platform, int Encoding, byte[] Subtable)[] subtables)
    {
        var header = new List<byte>([.. U16(0), .. U16(subtables.Length)]);
        var offset = 4 + (subtables.Length * 8);
        foreach (var (platform, encoding, subtable) in subtables)
        {
            header.AddRange(U16(platform));
            header.AddRange(U16(encoding));
            header.AddRange(U32((uint)offset));
            offset += subtable.Length;
        }

        return [.. header, .. subtables.SelectMany(static s => s.Subtable)];
    }

    /// <summary>Segments using <c>idDelta</c>: code <c>Start + i</c> maps to <c>FirstGlyph + i</c>.</summary>
    internal static byte[] CmapFormat4(params (int Start, int End, int FirstGlyph)[] segments) =>
        CmapFormat4Core([.. segments.Select(static s => (s.Start, s.End, Delta: (s.FirstGlyph - s.Start) & 0xFFFF, Glyphs: (ushort[]?)null))]);

    /// <summary>One segment that reads glyph IDs through <c>idRangeOffset</c> and <c>glyphIdArray</c>.</summary>
    internal static byte[] CmapFormat4Indexed(int start, int delta, params ushort[] glyphs) =>
        CmapFormat4Core([(start, start + glyphs.Length - 1, delta & 0xFFFF, glyphs)]);

    internal static byte[] CmapFormat12(params (int Start, int End, int FirstGlyph)[] groups) =>
    [
        .. U16(12), .. U16(0), .. U32((uint)(16 + (12 * groups.Length))), .. U32(0), .. U32((uint)groups.Length),
        .. groups.SelectMany(static g => (byte[])[.. U32((uint)g.Start), .. U32((uint)g.End), .. U32((uint)g.FirstGlyph)]),
    ];

    internal static byte[] NameTable(string postScriptName, string family)
    {
        (int Id, byte[] Value)[] records = [(1, Encoding.BigEndianUnicode.GetBytes(family)), (6, Encoding.BigEndianUnicode.GetBytes(postScriptName))];
        var table = new List<byte>([.. U16(0), .. U16(records.Length), .. U16(6 + (12 * records.Length))]);
        var offset = 0;
        foreach (var (id, value) in records)
        {
            table.AddRange([.. U16(3), .. U16(1), .. U16(0x409), .. U16(id), .. U16(value.Length), .. U16(offset)]);
            offset += value.Length;
        }

        return [.. table, .. records.SelectMany(static r => r.Value)];
    }

    private static byte[] CmapFormat4Core((int Start, int End, int Delta, ushort[]? Glyphs)[] segments)
    {
        (int Start, int End, int Delta, ushort[]? Glyphs)[] all = [.. segments, (0xFFFF, 0xFFFF, 1, null)];
        var glyphArray = new List<ushort>();
        var rangeOffsets = new List<int>();
        for (var i = 0; i < all.Length; i++)
        {
            if (all[i].Glyphs is { } glyphs)
            {
                // Offset from this idRangeOffset slot to the segment's first glyphIdArray entry.
                rangeOffsets.Add(2 * (all.Length - i + glyphArray.Count));
                glyphArray.AddRange(glyphs);
            }
            else
            {
                rangeOffsets.Add(0);
            }
        }

        var length = 16 + (8 * all.Length) + (2 * glyphArray.Count);
        return
        [
            .. U16(4), .. U16(length), .. U16(0), .. U16(all.Length * 2), .. new byte[6],
            .. all.SelectMany(static s => U16(s.End)),
            .. U16(0),
            .. all.SelectMany(static s => U16(s.Start)),
            .. all.SelectMany(static s => U16(s.Delta)),
            .. rangeOffsets.SelectMany(static o => U16(o)),
            .. glyphArray.SelectMany(static g => U16(g)),
        ];
    }

    private static byte[] U16(int value) => [(byte)(value >> 8), (byte)value];

    private static byte[] U32(uint value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
}
