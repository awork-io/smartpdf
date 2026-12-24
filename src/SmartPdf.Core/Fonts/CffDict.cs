using System.Buffers;
using System.Buffers.Binary;

namespace SmartPdf.Core.Fonts;

/// <summary>
/// A CFF <c>DICT</c>: operators preceded by their operands.
/// </summary>
internal sealed class CffDict
{
    private const int Escape = 12;

    private readonly List<CffDictEntry> _entries;

    private CffDict(List<CffDictEntry> entries) => _entries = entries;

    internal static CffDict Empty { get; } = new([]);

    internal IReadOnlyList<CffDictEntry> Entries => _entries;

    internal static CffDict Parse(ReadOnlyMemory<byte> data)
    {
        var entries = new List<CffDictEntry>();
        var span = data.Span;
        var operands = 0;
        for (var position = 0; position < span.Length;)
        {
            int first = span[position];
            if (first > 21)
            {
                position += OperandLength(span[position..]);
                continue;
            }

            var length = first == Escape ? 2 : 1;
            if (position + length > span.Length)
            {
                throw Malformed();
            }

            var id = first == Escape ? 1200 + span[position + 1] : first;
            entries.Add(new CffDictEntry(id, data[operands..position]));
            position += length;
            operands = position;
        }

        return new CffDict(entries);
    }

    /// <summary>Appends one entry unchanged.</summary>
    internal static void Write(ArrayBufferWriter<byte> output, CffDictEntry entry)
    {
        output.Write(entry.Operands.Span);
        WriteOperator(output, entry.Operator);
    }

    /// <summary>
    /// Appends one entry with integer operands. Every operand takes five bytes, so the size of a dictionary does
    /// not depend on the offsets in it.
    /// </summary>
    internal static void Write(ArrayBufferWriter<byte> output, int id, params ReadOnlySpan<int> operands)
    {
        Span<byte> number = stackalloc byte[5];
        number[0] = 29;
        foreach (var operand in operands)
        {
            BinaryPrimitives.WriteInt32BigEndian(number[1..], operand);
            output.Write(number);
        }

        WriteOperator(output, id);
    }

    /// <summary>Reads the integer operands of an operator.</summary>
    /// <returns><c>false</c> when the dictionary does not have the operator.</returns>
    internal bool TryGetIntegers(int id, int count, out int[] values)
    {
        values = [];
        var index = _entries.FindIndex(e => e.Operator == id);
        if (index < 0)
        {
            return false;
        }

        var span = _entries[index].Operands.Span;
        var result = new List<int>(count);
        for (var position = 0; position < span.Length; position += OperandLength(span[position..]))
        {
            result.Add(Integer(span[position..]));
        }

        values = result.Count == count ? [.. result] : throw Malformed();
        return true;
    }

    private static void WriteOperator(ArrayBufferWriter<byte> output, int id)
    {
        if (id >= 1200)
        {
            output.Write(new byte[] { Escape, (byte)(id - 1200) });
        }
        else
        {
            output.Write([(byte)id]);
        }
    }

    // The encoded size of the operand at the start of the span (CFF specification, table 3).
    private static int OperandLength(ReadOnlySpan<byte> span)
    {
        var length = span[0] switch
        {
            28 => 3,
            29 => 5,
            30 => RealLength(span),
            >= 32 and <= 246 => 1,
            >= 247 and <= 254 => 2,
            _ => throw Malformed(),
        };

        return length <= span.Length ? length : throw Malformed();
    }

    // A real is a string of nibbles that ends with 0xF.
    private static int RealLength(ReadOnlySpan<byte> span)
    {
        for (var i = 1; i < span.Length; i++)
        {
            if ((span[i] & 0x0F) == 0x0F || span[i] >> 4 == 0x0F)
            {
                return i + 1;
            }
        }

        throw Malformed();
    }

    private static int Integer(ReadOnlySpan<byte> span) => span[0] switch
    {
        28 => BinaryPrimitives.ReadInt16BigEndian(span[1..]),
        29 => BinaryPrimitives.ReadInt32BigEndian(span[1..]),
        >= 32 and <= 246 => span[0] - 139,
        >= 247 and <= 250 => ((span[0] - 247) * 256) + span[1] + 108,
        >= 251 and <= 254 => (-(span[0] - 251) * 256) - span[1] - 108,
        _ => throw Malformed(),
    };

    private static InvalidDataException Malformed() => new("A CFF DICT is malformed.");
}
