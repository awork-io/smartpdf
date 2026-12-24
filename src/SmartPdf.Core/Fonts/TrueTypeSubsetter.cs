using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace SmartPdf.Core.Fonts;

/// <summary>
/// Builds a retained-GID subset for embedding: glyph IDs stay the same and unused outlines become empty.
/// Only the tables a PDF <c>CIDFontType2</c> needs are kept.
/// </summary>
internal static class TrueTypeSubsetter
{
    /// <summary>Returns the subset font program.</summary>
    /// <param name="font">The full font.</param>
    /// <param name="glyphIds">Glyphs to keep. <c>.notdef</c> and composite components are added.</param>
    internal static byte[] Subset(TrueTypeFont font, IEnumerable<ushort> glyphIds)
    {
        var keep = Closure(font, glyphIds);

        var glyf = new ArrayBufferWriter<byte>();
        var offsets = new int[font.GlyphCount + 1];
        for (var glyph = 0; glyph < font.GlyphCount; glyph++)
        {
            offsets[glyph] = glyf.WrittenCount;
            if (keep[glyph])
            {
                var data = font.GetGlyphData((ushort)glyph);
                glyf.Write(data.Span);
                glyf.Write(new byte[Padding(data.Length)]);
            }
        }

        offsets[font.GlyphCount] = glyf.WrittenCount;

        // Short offsets are stored halved in 16 bits.
        var longOffsets = glyf.WrittenCount > 2 * ushort.MaxValue;
        var loca = new byte[offsets.Length * (longOffsets ? 4 : 2)];
        for (var i = 0; i < offsets.Length; i++)
        {
            if (longOffsets)
            {
                BinaryPrimitives.WriteUInt32BigEndian(loca.AsSpan(i * 4), (uint)offsets[i]);
            }
            else
            {
                BinaryPrimitives.WriteUInt16BigEndian(loca.AsSpan(i * 2), (ushort)(offsets[i] / 2));
            }
        }

        var head = Table(font, "head").ToArray();
        head.AsSpan(8, 4).Clear(); // checkSumAdjustment is computed over the finished file
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(50), (short)(longOffsets ? 1 : 0));

        var hhea = Table(font, "hhea").ToArray();
        var metricCount = Math.Min(BinaryPrimitives.ReadUInt16BigEndian(hhea.AsSpan(34)), (ushort)font.GlyphCount);
        BinaryPrimitives.WriteUInt16BigEndian(hhea.AsSpan(34), metricCount);

        // Some fonts truncate the trailing side bearings; the subset gets the full table.
        var hmtx = new byte[(metricCount * 4) + ((font.GlyphCount - metricCount) * 2)];
        var source = Table(font, "hmtx").Span;
        source[..Math.Min(source.Length, hmtx.Length)].CopyTo(hmtx);

        // In tag order, as the table directory requires.
        var tables = new List<(string Tag, ReadOnlyMemory<byte> Data)>();
        AddIfPresent(tables, font, "cvt ");
        AddIfPresent(tables, font, "fpgm");
        tables.Add(("glyf", glyf.WrittenMemory));
        tables.Add(("head", head));
        tables.Add(("hhea", hhea));
        tables.Add(("hmtx", hmtx));
        tables.Add(("loca", loca));
        tables.Add(("maxp", Table(font, "maxp")));
        AddIfPresent(tables, font, "prep");

        return Assemble(tables);
    }

    private static bool[] Closure(TrueTypeFont font, IEnumerable<ushort> glyphIds)
    {
        var keep = new bool[font.GlyphCount];
        var pending = new Stack<ushort>();
        pending.Push(0);
        foreach (var glyph in glyphIds)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(glyph, font.GlyphCount, nameof(glyphIds));
            pending.Push(glyph);
        }

        while (pending.TryPop(out var glyph))
        {
            if (keep[glyph])
            {
                continue;
            }

            keep[glyph] = true;
            foreach (var component in font.GetComponentGlyphIds(glyph))
            {
                pending.Push(component);
            }
        }

        return keep;
    }

    private static ReadOnlyMemory<byte> Table(TrueTypeFont font, string tag) =>
        font.TryGetTable(tag, out var table) ? table : throw new InvalidOperationException($"Parsed font lost its '{tag}' table.");

    private static void AddIfPresent(List<(string, ReadOnlyMemory<byte>)> tables, TrueTypeFont font, string tag)
    {
        if (font.TryGetTable(tag, out var table))
        {
            tables.Add((tag, table));
        }
    }

    private static byte[] Assemble(List<(string Tag, ReadOnlyMemory<byte> Data)> tables)
    {
        var headerLength = 12 + (16 * tables.Count);
        var font = new byte[headerLength + tables.Sum(static t => t.Data.Length + Padding(t.Data.Length))];
        var span = font.AsSpan();

        var entrySelector = int.Log2(tables.Count);
        var searchRange = 16 << entrySelector;
        BinaryPrimitives.WriteUInt32BigEndian(span, 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(span[4..], (ushort)tables.Count);
        BinaryPrimitives.WriteUInt16BigEndian(span[6..], (ushort)searchRange);
        BinaryPrimitives.WriteUInt16BigEndian(span[8..], (ushort)entrySelector);
        BinaryPrimitives.WriteUInt16BigEndian(span[10..], (ushort)((16 * tables.Count) - searchRange));

        var offset = headerLength;
        var headOffset = 0;
        for (var i = 0; i < tables.Count; i++)
        {
            var (tag, data) = tables[i];
            data.Span.CopyTo(span[offset..]);
            var record = span.Slice(12 + (16 * i), 16);
            Encoding.ASCII.GetBytes(tag, record);
            BinaryPrimitives.WriteUInt32BigEndian(record[4..], Checksum(span.Slice(offset, data.Length + Padding(data.Length))));
            BinaryPrimitives.WriteUInt32BigEndian(record[8..], (uint)offset);
            BinaryPrimitives.WriteUInt32BigEndian(record[12..], (uint)data.Length);
            if (tag == "head")
            {
                headOffset = offset;
            }

            offset += data.Length + Padding(data.Length);
        }

        BinaryPrimitives.WriteUInt32BigEndian(span[(headOffset + 8)..], unchecked(0xB1B0AFBA - Checksum(span)));
        return font;
    }

    private static int Padding(int length) => (4 - (length % 4)) % 4;

    // Sum of big-endian words; callers pass lengths that are multiples of four.
    private static uint Checksum(ReadOnlySpan<byte> data)
    {
        var sum = 0U;
        for (var i = 0; i < data.Length; i += 4)
        {
            sum = unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(data[i..]));
        }

        return sum;
    }
}
