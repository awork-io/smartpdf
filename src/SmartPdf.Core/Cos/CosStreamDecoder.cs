using System.Buffers;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace SmartPdf.Core.Cos;

/// <summary>
/// Removes <c>/FlateDecode</c> and its predictors (ISO 32000 §7.4.4).
/// </summary>
internal static class CosStreamDecoder
{
    private static readonly CosName FlateDecode = new("FlateDecode");

    /// <param name="stream">The stream to decode.</param>
    /// <param name="resolve">Resolves indirect <c>/Filter</c> and <c>/DecodeParms</c> values.</param>
    /// <param name="limit">Largest decompressed size allowed.</param>
    internal static ReadOnlyMemory<byte> Decode(CosStream stream, Func<CosObject, CosObject> resolve, int limit)
    {
        var filters = List(stream.Dictionary, "Filter", resolve);
        var parameters = List(stream.Dictionary, "DecodeParms", resolve);
        if (filters.Count > CosLimits.MaxFilters)
        {
            throw new CosFormatException($"The stream has more than {CosLimits.MaxFilters} filters.");
        }

        var data = stream.Data;
        for (var i = 0; i < filters.Count; i++)
        {
            if (filters[i] is not CosName name)
            {
                throw new CosFormatException("/Filter is not a name or an array of names.");
            }

            if (!name.Equals(FlateDecode))
            {
                throw new CosFormatException($"The filter /{name} is not supported; only /FlateDecode is.");
            }

            data = Inflate(data, limit);
            if (i < parameters.Count && parameters[i] is CosDictionary dictionary)
            {
                data = Unpredict(data, dictionary, resolve);
            }
        }

        return data;
    }

    // A single value or an array of values, one per filter.
    private static List<CosObject> List(CosDictionary dictionary, string key, Func<CosObject, CosObject> resolve)
    {
        var value = dictionary.TryGetValue(key, out var entry) ? resolve(entry) : CosNull.Instance;
        return value switch
        {
            CosNull => [],
            CosArray { Count: > CosLimits.MaxFilters } =>
                throw new CosFormatException($"The stream has more than {CosLimits.MaxFilters} filters."),
            CosArray array => [.. array.Select(resolve)],
            _ => [value],
        };
    }

    private static ReadOnlyMemory<byte> Inflate(ReadOnlyMemory<byte> data, int limit)
    {
        using var input = MemoryMarshal.TryGetArray(data, out var segment)
            ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
            : new MemoryStream(data.ToArray(), writable: false);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        var output = new ArrayBufferWriter<byte>();
        try
        {
            int read;
            while ((read = zlib.Read(output.GetSpan(16 * 1024))) > 0)
            {
                output.Advance(read);
                if (output.WrittenCount > limit)
                {
                    var size = limit >= 1 << 20 ? $"{limit >> 20} MB" : $"{limit} bytes";
                    throw new CosFormatException($"The stream decompresses to more than the limit of {size}.");
                }
            }
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            // zlib reports bad data as InvalidDataException and, for example, a preset dictionary as IOException.
            throw new CosFormatException("The /FlateDecode data is corrupt.");
        }

        return output.WrittenMemory;
    }

    private static ReadOnlyMemory<byte> Unpredict(
        ReadOnlyMemory<byte> data,
        CosDictionary parameters,
        Func<CosObject, CosObject> resolve)
    {
        var predictor = Parameter("Predictor", 1);
        if (predictor == 1)
        {
            return data;
        }

        var colors = Parameter("Colors", 1);
        var bits = Parameter("BitsPerComponent", 8);
        var columns = Parameter("Columns", 1);
        if (colors is < 1 or > 32 || bits is not (1 or 2 or 4 or 8 or 16) || columns is < 1 or > 1 << 20)
        {
            throw new CosFormatException("Invalid predictor parameters.");
        }

        var rowLength = (int)(((colors * bits * columns) + 7) / 8);
        var bytesPerPixel = (int)(((colors * bits) + 7) / 8);
        return predictor switch
        {
            2 when bits is 8 or 16 => UndoTiff(data.Span, rowLength, (int)colors, (int)bits / 8),
            2 => throw new CosFormatException("The TIFF predictor is supported for 8 and 16 bits per component only."),
            >= 10 and <= 15 => UndoPng(data.Span, rowLength, bytesPerPixel),
            _ => throw new CosFormatException($"Unknown predictor {predictor}."),
        };

        long Parameter(string key, long fallback) =>
            parameters.TryGetValue(key, out var value) && resolve(value) is CosInteger integer ? integer.Value : fallback;
    }

    private static byte[] UndoTiff(ReadOnlySpan<byte> data, int rowLength, int colors, int size)
    {
        ThrowIfPartialRow(data.Length, rowLength);
        var output = data.ToArray();
        var distance = colors * size;
        for (var row = 0; row < output.Length; row += rowLength)
        {
            for (var i = distance; i < rowLength; i += size)
            {
                var at = row + i;
                if (size == 1)
                {
                    output[at] += output[at - distance];
                }
                else
                {
                    var sum = ((output[at] << 8) | output[at + 1])
                        + ((output[at - distance] << 8) | output[at - distance + 1]);
                    output[at] = (byte)(sum >> 8);
                    output[at + 1] = (byte)sum;
                }
            }
        }

        return output;
    }

    // Each row is one filter type byte and the filtered bytes (RFC 2083 §6).
    private static byte[] UndoPng(ReadOnlySpan<byte> data, int rowLength, int bytesPerPixel)
    {
        ThrowIfPartialRow(data.Length, rowLength + 1);
        var rows = data.Length / (rowLength + 1);
        var output = new byte[rows * rowLength];
        for (var row = 0; row < rows; row++)
        {
            var filter = data[row * (rowLength + 1)];
            var source = data.Slice((row * (rowLength + 1)) + 1, rowLength);
            var at = row * rowLength;
            for (var i = 0; i < rowLength; i++, at++)
            {
                int left = i >= bytesPerPixel ? output[at - bytesPerPixel] : 0;
                int up = row > 0 ? output[at - rowLength] : 0;
                int upLeft = row > 0 && i >= bytesPerPixel ? output[at - rowLength - bytesPerPixel] : 0;
                var predicted = filter switch
                {
                    0 => 0,
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, upLeft),
                    _ => throw new CosFormatException($"Unknown PNG predictor row filter {filter}."),
                };
                output[at] = (byte)(source[i] + predicted);
            }
        }

        return output;
    }

    private static int Paeth(int left, int up, int upLeft)
    {
        var estimate = left + up - upLeft;
        var toLeft = Math.Abs(estimate - left);
        var toUp = Math.Abs(estimate - up);
        var toUpLeft = Math.Abs(estimate - upLeft);
        if (toLeft <= toUp && toLeft <= toUpLeft)
        {
            return left;
        }

        return toUp <= toUpLeft ? up : upLeft;
    }

    private static void ThrowIfPartialRow(int length, int rowLength)
    {
        if (length % rowLength != 0)
        {
            throw new CosFormatException("The predictor data ends inside a row.");
        }
    }
}
