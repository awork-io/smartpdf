namespace SmartPdf.Core.Fonts;

/// <summary>
/// Bounds-checked reads from one OpenType layout table. It also limits how many entries may be parsed,
/// so offsets that point at the same data many times cannot make a small font use unbounded memory.
/// </summary>
internal sealed class LayoutReader(ReadOnlyMemory<byte> table)
{
    private long _remaining = (16L * table.Length) + 4096;

    internal ushort UInt16(int offset) => FontData.UInt16(Slice(offset, 2), 0);

    internal short Int16(int offset) => FontData.Int16(Slice(offset, 2), 0);

    internal uint UInt32(int offset) => FontData.UInt32(Slice(offset, 4), 0);

    internal string Tag(int offset) => string.Create(4, Slice(offset, 4), static (tag, bytes) =>
    {
        for (var i = 0; i < tag.Length; i++)
        {
            tag[i] = (char)bytes.Span[i];
        }
    });

    internal ReadOnlyMemory<byte> Slice(long offset, long length) => FontData.Slice(table, offset, length, "layout table");

    /// <summary>Reads a 16-bit array and counts its entries against the limit.</summary>
    internal ushort[] UInt16Array(int offset, int count)
    {
        var bytes = Slice(offset, 2L * count);
        Charge(count);
        var values = new ushort[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = FontData.UInt16(bytes, 2 * i);
        }

        return values;
    }

    /// <summary>Reads a count followed by that many 16-bit values.</summary>
    internal ushort[] CountedArray(int offset) => UInt16Array(offset + 2, UInt16(offset));

    /// <summary>Counts parsed entries against the limit.</summary>
    internal void Charge(int count)
    {
        _remaining -= count + 1;
        if (_remaining < 0)
        {
            throw new InvalidDataException("The layout table repeats its data too often.");
        }
    }
}
