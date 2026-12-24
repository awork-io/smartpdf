using System.Buffers.Binary;
using System.Text;

namespace SmartPdf.Tests.Fonts;

/// <summary>Test-side sfnt reader, independent of the parser under test. Subsets have no cmap.</summary>
internal sealed class SfntInspector
{
    private readonly byte[] _data;
    private readonly Dictionary<string, (uint Checksum, int Offset, int Length)> _tables = [];

    internal SfntInspector(byte[] data)
    {
        _data = data;
        var count = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
        var tags = new List<string>();
        for (var i = 0; i < count; i++)
        {
            var record = data.AsSpan(12 + (16 * i), 16);
            var tag = Encoding.ASCII.GetString(record[..4]);
            tags.Add(tag);
            _tables[tag] = (
                BinaryPrimitives.ReadUInt32BigEndian(record[4..]),
                (int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]),
                (int)BinaryPrimitives.ReadUInt32BigEndian(record[12..]));
        }

        Tags = tags;
    }

    internal IReadOnlyList<string> Tags { get; }

    internal bool IsLongLoca => BinaryPrimitives.ReadInt16BigEndian(Table("head")[50..]) == 1;

    internal int GlyphCount => BinaryPrimitives.ReadUInt16BigEndian(Table("maxp")[4..]);

    internal ReadOnlySpan<byte> Table(string tag) => _data.AsSpan(_tables[tag].Offset, _tables[tag].Length);

    internal int TableOffset(string tag) => _tables[tag].Offset;

    internal uint DeclaredChecksum(string tag) => _tables[tag].Checksum;

    internal ReadOnlySpan<byte> Glyph(int glyphId)
    {
        var (start, end) = (Offset(glyphId), Offset(glyphId + 1));
        return Table("glyf")[start..end];
    }

    internal static uint Checksum(ReadOnlySpan<byte> data)
    {
        uint sum = 0;
        Span<byte> word = stackalloc byte[4];
        for (var i = 0; i < data.Length; i += 4)
        {
            word.Clear();
            data.Slice(i, Math.Min(4, data.Length - i)).CopyTo(word);
            sum += BinaryPrimitives.ReadUInt32BigEndian(word);
        }

        return sum;
    }

    private int Offset(int index) => IsLongLoca
        ? (int)BinaryPrimitives.ReadUInt32BigEndian(Table("loca")[(index * 4)..])
        : 2 * BinaryPrimitives.ReadUInt16BigEndian(Table("loca")[(index * 2)..]);
}
