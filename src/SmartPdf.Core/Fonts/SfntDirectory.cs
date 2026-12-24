using System.Text;

namespace SmartPdf.Core.Fonts;

/// <summary>
/// The table directory of an sfnt font file.
/// </summary>
internal sealed class SfntDirectory
{
    private readonly Dictionary<string, ReadOnlyMemory<byte>> _tables = new(StringComparer.Ordinal);

    internal SfntDirectory(ReadOnlyMemory<byte> data)
    {
        var version = data.Length >= 12 ? FontData.UInt32(data, 0) : 0;
        switch (version)
        {
            case 0x00010000 or 0x74727565: // 1.0 or 'true'
                break;
            case 0x4F54544F: // 'OTTO'
                HasCffOutlines = true;
                break;
            case 0x74746366: // 'ttcf'
                throw new InvalidDataException("Font collections are not supported.");
            default:
                throw new InvalidDataException("Not a TrueType or OpenType (sfnt) font.");
        }

        var count = FontData.UInt16(data, 4);
        var records = FontData.Slice(data, 12, count * 16, "sfnt table directory");
        for (var i = 0; i < count; i++)
        {
            var record = records.Slice(i * 16, 16);
            var tag = Encoding.Latin1.GetString(record.Span[..4]);
            _tables.TryAdd(tag, FontData.Slice(data, FontData.UInt32(record, 8), FontData.UInt32(record, 12), $"'{tag}' table"));
        }
    }

    internal bool HasCffOutlines { get; }

    internal bool TryGet(string tag, out ReadOnlyMemory<byte> table) => _tables.TryGetValue(tag, out table);

    internal ReadOnlyMemory<byte> Require(string tag, int minimumLength)
    {
        if (!_tables.TryGetValue(tag, out var table))
        {
            throw new InvalidDataException($"The font has no '{tag}' table.");
        }

        return table.Length >= minimumLength ? table : throw new InvalidDataException($"The '{tag}' table is truncated.");
    }
}
