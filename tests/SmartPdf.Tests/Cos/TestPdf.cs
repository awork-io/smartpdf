using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

/// <summary>
/// Builds PDF files by hand, including the forms <see cref="CosWriter"/> does not write: cross-reference and
/// object streams, hybrid files and broken input.
/// </summary>
internal sealed class TestPdf
{
    private readonly ArrayBufferWriter<byte> _file = new();
    private readonly SortedDictionary<int, (int Type, long Field2, int Field3)> _pending = [];
    private int _size = 1;
    private int? _previous;

    internal TestPdf(string version = "1.7", string prefix = "")
    {
        Append(prefix);
        HeaderOffset = Position;
        Append($"%PDF-{version}\n%âãÏÓ\n");
        _pending[0] = (0, 0, 65535);
    }

    internal int HeaderOffset { get; }

    internal int Position => _file.WrittenCount;

    /// <summary>A catalog, a page tree and one A4 page with one content stream, as objects 1 to 4.</summary>
    internal static TestPdf SinglePage(string content = "0 0 m 9 9 l S")
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        pdf.Add(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << >> /Contents 4 0 R >>");
        pdf.AddStream(4, string.Empty, Encoding.ASCII.GetBytes(content));
        return pdf;
    }

    internal static byte[] Deflate(ReadOnlySpan<byte> data)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return compressed.ToArray();
    }

    internal static CosDocument Open(byte[] bytes)
    {
        Assert.True(CosReader.TryOpen(bytes, out var document, out var error), error);
        return document;
    }

    internal static string OpenError(byte[] bytes)
    {
        Assert.False(CosReader.TryOpen(bytes, out var document, out var error));
        Assert.Null(document);
        Assert.NotEmpty(error);
        return error;
    }

    internal void Append(string text) => _file.Write(Encoding.Latin1.GetBytes(text));

    internal void Add(int number, string body, int generation = 0)
    {
        _pending[number] = (1, Position - HeaderOffset, generation);
        Append($"{number} {generation} obj\n{body}\nendobj\n");
    }

    internal void AddStream(int number, string entries, ReadOnlySpan<byte> data)
    {
        _pending[number] = (1, Position - HeaderOffset, 0);
        Append($"{number} 0 obj\n<< {entries} /Length {data.Length} >>\nstream\n");
        _file.Write(data);
        Append("\nendstream\nendobj\n");
    }

    internal void AddObjectStream(
        int number,
        IReadOnlyList<(int Number, string Body)> items,
        string entries = "",
        bool compress = true)
    {
        var header = new StringBuilder();
        var bodies = new StringBuilder();
        for (var i = 0; i < items.Count; i++)
        {
            header.Append(CultureInfo.InvariantCulture, $"{items[i].Number} {bodies.Length} ");
            bodies.Append(items[i].Body).Append('\n');
            _pending[items[i].Number] = (2, number, i);
        }

        var data = Encoding.Latin1.GetBytes(header.ToString() + bodies);
        var filter = compress ? "/Filter /FlateDecode" : string.Empty;
        AddStream(number, $"/Type /ObjStm /N {items.Count} /First {header.Length} {filter} {entries}", compress ? Deflate(data) : data);
    }

    internal void Free(int number, int generation = 1) => _pending[number] = (0, 0, generation);

    /// <summary>Lists an object again, after a cross-reference stream took the pending entries.</summary>
    internal void Restore(int number, int offset) => _pending[number] = (1, offset - HeaderOffset, 0);

    /// <summary>Points an entry at a slot of an object stream.</summary>
    internal void Compressed(int number, int stream, int index) => _pending[number] = (2, stream, index);

    /// <summary>Ends a revision with a classic table.</summary>
    internal void FinishTable(string trailer = "/Root 1 0 R")
    {
        var offset = Position - HeaderOffset;
        Append("xref\n");
        var numbers = _pending.Where(static p => p.Value.Type != 2).Select(static p => p.Key).ToArray();
        for (var start = 0; start < numbers.Length;)
        {
            var end = start + 1;
            while (end < numbers.Length && numbers[end] == numbers[end - 1] + 1)
            {
                end++;
            }

            Append($"{numbers[start]} {end - start}\n");
            for (; start < end; start++)
            {
                var (type, field2, field3) = _pending[numbers[start]];
                Append(string.Create(CultureInfo.InvariantCulture, $"{field2:D10} {field3:D5} {(type == 1 ? 'n' : 'f')}\r\n"));
            }
        }

        _size = Math.Max(_size, _pending.Count == 0 ? 0 : _pending.Keys.Last() + 1);
        var previous = _previous is { } p ? $"/Prev {p}" : string.Empty;
        Append($"trailer\n<< /Size {_size} {previous} {trailer} >>\n");
        End(offset);
    }

    /// <summary>Ends a revision with a cross-reference stream, which lists itself.</summary>
    internal void FinishStream(int number, string trailer = "/Root 1 0 R", int predictor = 12, bool compress = true) =>
        End(AddCrossReferenceStream(number, trailer, predictor, compress));

    /// <summary>Writes a cross-reference stream without ending the revision, for hybrid files.</summary>
    internal int AddCrossReferenceStream(int number, string trailer, int predictor = 12, bool compress = true)
    {
        const int Width = 7;
        var offset = Position - HeaderOffset;
        _pending[number] = (1, offset, 0);
        _size = Math.Max(_size, _pending.Keys.Last() + 1);
        var index = new StringBuilder();
        var rows = new MemoryStream();
        var row = new byte[Width];
        foreach (var (entry, (type, field2, field3)) in _pending)
        {
            index.Append(CultureInfo.InvariantCulture, $"{entry} 1 ");
            row[0] = (byte)type;
            BinaryPrimitives.WriteUInt32BigEndian(row.AsSpan(1), (uint)field2);
            BinaryPrimitives.WriteUInt16BigEndian(row.AsSpan(5), (ushort)field3);
            rows.Write(row);
        }

        _pending.Clear();
        var data = rows.ToArray();
        var parms = string.Empty;
        if (predictor > 1)
        {
            data = PngEncode(data, Width, 1, static row => row % 5);
            parms = $"/DecodeParms << /Predictor {predictor} /Columns {Width} >>";
        }

        var previous = _previous is { } p ? $"/Prev {p}" : string.Empty;
        var filter = compress ? $"/Filter /FlateDecode {parms}" : string.Empty;
        AddStream(number, $"/Type /XRef /Size {_size} /W [1 4 2] /Index [{index}] {filter} {previous} {trailer}", compress ? Deflate(data) : data);
        _pending.Clear();
        return offset;
    }

    /// <summary>Applies PNG row filters; <paramref name="filter"/> picks the type (0 to 4) of each row.</summary>
    internal static byte[] PngEncode(byte[] data, int rowLength, int bytesPerPixel, Func<int, int> filter)
    {
        var output = new MemoryStream();
        for (var row = 0; row * rowLength < data.Length; row++)
        {
            var type = filter(row);
            output.WriteByte((byte)type);
            for (var i = 0; i < rowLength; i++)
            {
                var at = (row * rowLength) + i;
                int left = i >= bytesPerPixel ? data[at - bytesPerPixel] : 0;
                int up = row > 0 ? data[at - rowLength] : 0;
                int upLeft = row > 0 && i >= bytesPerPixel ? data[at - rowLength - bytesPerPixel] : 0;
                var p = left + up - upLeft;
                var paeth = Math.Abs(p - left) <= Math.Abs(p - up) && Math.Abs(p - left) <= Math.Abs(p - upLeft)
                    ? left
                    : Math.Abs(p - up) <= Math.Abs(p - upLeft) ? up : upLeft;
                var predicted = type switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, _ => paeth };
                output.WriteByte((byte)(data[at] - predicted));
            }
        }

        return output.ToArray();
    }

    internal void End(int crossReferenceOffset)
    {
        _pending.Clear();
        _previous = crossReferenceOffset;
        Append($"startxref\n{crossReferenceOffset}\n%%EOF\n");
    }

    internal byte[] ToArray() => _file.WrittenSpan.ToArray();
}
