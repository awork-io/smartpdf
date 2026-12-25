namespace SmartPdf.Core.Cos;

/// <summary>
/// A decompressed object stream (ISO 32000 §7.5.7). Each object is parsed only within its own bytes.
/// </summary>
internal sealed class CosObjectStream
{
    private readonly ReadOnlyMemory<byte> _data;
    private readonly (int Number, int Start)[] _objects;
    private readonly Dictionary<long, int> _slots = [];

    private CosObjectStream(ReadOnlyMemory<byte> data, (int Number, int Start)[] objects, CosObject? extends)
    {
        _data = data;
        _objects = objects;
        Extends = extends;
        for (var i = 0; i < objects.Length; i++)
        {
            _slots.TryAdd(objects[i].Number, i);
        }
    }

    /// <summary>Gets the <c>/Extends</c> entry.</summary>
    internal CosObject? Extends { get; }

    /// <param name="stream">The <c>/ObjStm</c> stream.</param>
    /// <param name="data">Its decoded data.</param>
    /// <param name="resolve">Resolves indirect <c>/N</c> and <c>/First</c> values.</param>
    internal static CosObjectStream Read(CosStream stream, ReadOnlyMemory<byte> data, Func<CosObject, CosObject> resolve)
    {
        var count = Integer("N");
        var first = Integer("First");

        // Every object needs at least "n o " in the header.
        if (first > data.Length || count > (first + 1) / 4)
        {
            throw new CosFormatException("The object stream's /N and /First do not fit its data.");
        }

        var parser = new CosParser(data.Span[..(int)first]);
        var objects = new (int Number, int Start)[count];
        for (var i = 0; i < objects.Length; i++)
        {
            var number = parser.ReadInteger();
            var offset = parser.ReadInteger();
            var previous = i == 0 ? -1 : objects[i - 1].Start - first;
            if (number > CosIndirectReference.MaxObjectNumber || offset <= previous || offset >= data.Length - first)
            {
                throw new CosFormatException("The object stream header is invalid; offsets must increase.");
            }

            objects[i] = ((int)number, (int)(first + offset));
        }

        return new CosObjectStream(data, objects, stream.Dictionary.TryGetValue("Extends", out var extends) ? extends : null);

        long Integer(string key) =>
            stream.Dictionary.TryGetValue(key, out var value) && resolve(value) is CosInteger { Value: >= 0 } integer
                ? integer.Value
                : throw new CosFormatException($"The object stream has no valid /{key}.");
    }

    /// <summary>Gets the bytes of an object, preferring the slot the cross-reference names.</summary>
    internal bool TryGet(int number, long index, out ReadOnlyMemory<byte> bytes)
    {
        var slot = index >= 0 && index < _objects.Length && _objects[index].Number == number
            ? (int)index
            : _slots.GetValueOrDefault(number, -1);
        if (slot < 0)
        {
            bytes = default;
            return false;
        }

        var end = slot + 1 < _objects.Length ? _objects[slot + 1].Start : _data.Length;
        bytes = _data[_objects[slot].Start..end];
        return true;
    }
}
