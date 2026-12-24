using System.Buffers;
using System.Buffers.Binary;

namespace SmartPdf.Core.Fonts;

/// <summary>
/// A CFF <c>INDEX</c>: a list of byte strings. Offsets are checked once when it is read.
/// </summary>
internal readonly struct CffIndex
{
    private readonly int _offsetSize;

    private CffIndex(ReadOnlyMemory<byte> data, int count, int offsetSize)
    {
        Data = data;
        Count = count;
        _offsetSize = offsetSize;
    }

    /// <summary>Gets the whole index as it is stored.</summary>
    internal ReadOnlyMemory<byte> Data { get; }

    internal int Count { get; }

    internal ReadOnlyMemory<byte> this[int item]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(item, Count);
            var start = DataStart + Offset(item);
            return Data[start..(DataStart + Offset(item + 1))];
        }
    }

    // Offsets are 1-based: this is the position before the first byte of the items.
    private int DataStart => 3 + ((Count + 1) * _offsetSize) - 1;

    internal static CffIndex Read(ReadOnlyMemory<byte> table, long position)
    {
        var count = FontData.UInt16(FontData.Slice(table, position, 2, "CFF INDEX"), 0);
        if (count == 0)
        {
            return new CffIndex(table.Slice((int)position, 2), 0, 0);
        }

        int offsetSize = FontData.Slice(table, position + 2, 1, "CFF INDEX").Span[0];
        if (offsetSize is < 1 or > 4)
        {
            throw new InvalidDataException("A CFF INDEX has an invalid offset size.");
        }

        var headerLength = 3 + ((count + 1L) * offsetSize);
        var header = FontData.Slice(table, position, headerLength, "CFF INDEX");
        var previous = 1L;
        for (var i = 0; i <= count; i++)
        {
            var offset = ReadOffset(header.Span.Slice(3 + (i * offsetSize), offsetSize));
            if (offset < previous || (i == 0 && offset != 1))
            {
                throw new InvalidDataException("A CFF INDEX has invalid offsets.");
            }

            previous = offset;
        }

        var data = FontData.Slice(table, position, headerLength + previous - 1, "CFF INDEX");
        return new CffIndex(data, count, offsetSize);
    }

    /// <summary>Appends <paramref name="items"/> as an index.</summary>
    internal static void Write(ArrayBufferWriter<byte> output, IReadOnlyList<ReadOnlyMemory<byte>> items)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteUInt16BigEndian(word, checked((ushort)items.Count));
        output.Write(word[..2]);
        if (items.Count == 0)
        {
            return;
        }

        var end = 1U;
        foreach (var item in items)
        {
            end = checked(end + (uint)item.Length);
        }

        var offsetSize = end switch { <= 0xFF => 1, <= 0xFFFF => 2, <= 0xFFFFFF => 3, _ => 4 };
        output.Write([(byte)offsetSize]);

        var offset = 1U;
        for (var i = 0; i <= items.Count; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(word, offset);
            output.Write(word[(4 - offsetSize)..]);
            if (i < items.Count)
            {
                offset += (uint)items[i].Length;
            }
        }

        foreach (var item in items)
        {
            output.Write(item.Span);
        }
    }

    private static long ReadOffset(ReadOnlySpan<byte> bytes)
    {
        var value = 0L;
        foreach (var b in bytes)
        {
            value = (value << 8) | b;
        }

        return value;
    }

    private int Offset(int index) => (int)ReadOffset(Data.Span.Slice(3 + (index * _offsetSize), _offsetSize));
}
