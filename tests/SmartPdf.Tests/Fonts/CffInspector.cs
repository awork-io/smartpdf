using System.Buffers.Binary;
using System.Text;

namespace SmartPdf.Tests.Fonts;

/// <summary>Test-side CFF reader for CID-keyed programs, independent of the parser under test.</summary>
internal sealed class CffInspector
{
    private readonly byte[] _data;

    internal CffInspector(byte[] data)
    {
        _data = data;
        var position = (int)data[2];
        Name = Encoding.ASCII.GetString(Index(ref position).Single());
        TopDict = Dict(Index(ref position).Single(), out var order);
        FirstOperator = order[0];
        Strings = [.. Index(ref position).Select(static s => Encoding.ASCII.GetString(s))];
        GlobalSubrs = Index(ref position);

        position = TopDict[17][0];
        CharStrings = Index(ref position);

        position = TopDict[1236][0];
        FontDicts = [.. Index(ref position).Select(static d => Dict(d, out _))];
    }

    internal string Name { get; }

    /// <summary>Operators are numbered as in the specification; two-byte operators are <c>1200 + second byte</c>.</summary>
    internal Dictionary<int, int[]> TopDict { get; }

    internal int FirstOperator { get; }

    internal List<string> Strings { get; }

    internal List<byte[]> GlobalSubrs { get; }

    internal List<byte[]> CharStrings { get; }

    internal List<Dictionary<int, int[]>> FontDicts { get; }

    /// <summary>The CID of every glyph.</summary>
    internal int[] Charset()
    {
        var cids = new List<int> { 0 };
        var position = TopDict[15][0];
        var format = _data[position++];
        while (cids.Count < CharStrings.Count)
        {
            var first = U16(position);
            position += 2;
            var left = 0;
            if (format == 1)
            {
                left = _data[position++];
            }
            else if (format == 2)
            {
                left = U16(position);
                position += 2;
            }

            cids.AddRange(Enumerable.Range(first, left + 1));
        }

        return [.. cids];
    }

    /// <summary>The Font DICT of a glyph (FDSelect format 3).</summary>
    internal int FontDictOf(int glyphId)
    {
        var position = TopDict[1237][0];
        Assert(_data[position] == 3);
        var ranges = U16(position + 1);
        for (var i = 0; i < ranges; i++)
        {
            var range = position + 3 + (3 * i);
            if (glyphId >= U16(range) && glyphId < U16(range + 3))
            {
                return _data[range + 2];
            }
        }

        throw new InvalidOperationException($"No Font DICT for glyph {glyphId}.");
    }

    /// <summary>The local subroutines of a Font DICT; empty when it has none.</summary>
    internal List<byte[]> LocalSubrs(int fontDict)
    {
        var (size, offset) = (FontDicts[fontDict][18][0], FontDicts[fontDict][18][1]);
        var dict = Dict(_data.AsSpan(offset, size).ToArray(), out _);
        if (!dict.TryGetValue(19, out var subrs))
        {
            return [];
        }

        var position = offset + subrs[0];
        return Index(ref position);
    }

    private static void Assert(bool condition)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Unexpected CFF structure.");
        }
    }

    private static Dictionary<int, int[]> Dict(byte[] data, out List<int> order)
    {
        var entries = new Dictionary<int, int[]>();
        order = [];
        var operands = new List<int>();
        for (var i = 0; i < data.Length;)
        {
            int b = data[i++];
            if (b <= 21)
            {
                var op = b == 12 ? 1200 + data[i++] : b;
                entries.Add(op, [.. operands]);
                order.Add(op);
                operands.Clear();
            }
            else if (b == 28)
            {
                operands.Add(BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(i)));
                i += 2;
            }
            else if (b == 29)
            {
                operands.Add(BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(i)));
                i += 4;
            }
            else if (b == 30)
            {
                while ((data[i] & 0x0F) != 0x0F && data[i] >> 4 != 0x0F)
                {
                    i++;
                }

                i++;
                operands.Add(0); // reals are not asserted
            }
            else if (b <= 246)
            {
                operands.Add(b - 139);
            }
            else
            {
                operands.Add(b <= 250 ? ((b - 247) * 256) + data[i] + 108 : (-(b - 251) * 256) - data[i] - 108);
                i++;
            }
        }

        return entries;
    }

    private int U16(int position) => BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(position));

    private List<byte[]> Index(ref int position)
    {
        var count = U16(position);
        position += 2;
        var items = new List<byte[]>(count);
        if (count == 0)
        {
            return items;
        }

        int size = _data[position++];
        var offsets = new int[count + 1];
        for (var i = 0; i <= count; i++)
        {
            for (var k = 0; k < size; k++)
            {
                offsets[i] = (offsets[i] << 8) | _data[position++];
            }
        }

        for (var i = 0; i < count; i++)
        {
            items.Add(_data[(position + offsets[i] - 1)..(position + offsets[i + 1] - 1)]);
        }

        position += offsets[count] - 1;
        return items;
    }
}
