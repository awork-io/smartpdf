namespace SmartPdf.Core.Cos;

/// <summary>
/// An <c>n g obj … endobj</c> definition read from a file.
/// </summary>
internal readonly record struct CosIndirectObject(CosIndirectReference Reference, CosObject Value, int End)
{
    /// <summary>
    /// Reads the definition at <paramref name="offset"/>. Stream data is not copied.
    /// </summary>
    /// <param name="data">The file.</param>
    /// <param name="offset">Where the object number starts.</param>
    /// <param name="resolve">Resolves an indirect <c>/Length</c>.</param>
    internal static CosIndirectObject Read(ReadOnlyMemory<byte> data, int offset, Func<CosObject, CosObject> resolve)
    {
        var parser = new CosParser(data.Span, offset);
        var number = parser.ReadInteger();
        var generation = parser.ReadInteger();
        parser.Expect("obj"u8);
        if (number is < 1 or > CosIndirectReference.MaxObjectNumber || generation > ushort.MaxValue)
        {
            throw new CosFormatException($"Invalid object number {number} {generation} at byte {offset}.");
        }

        var value = parser.ReadValue();
        if (parser.TryRead("stream"u8))
        {
            var dictionary = value as CosDictionary
                ?? throw new CosFormatException($"Object {number} has stream data but no dictionary.");
            parser.SkipStreamEndOfLine();
            var start = parser.Position;
            if (!dictionary.TryGetValue("Length", out var entry)
                || resolve(entry) is not CosInteger length
                || length.Value < 0
                || length.Value > data.Length - start)
            {
                throw new CosFormatException($"Object {number} has no usable /Length.");
            }

            var stream = new CosStream(data.Slice(start, (int)length.Value));
            foreach (var (key, item) in dictionary)
            {
                stream.Dictionary[key] = item;
            }

            parser.Position = start + (int)length.Value;
            parser.Expect("endstream"u8);
            value = stream;
        }

        parser.Expect("endobj"u8);
        return new CosIndirectObject(new CosIndirectReference((int)number, (int)generation), value, parser.Position);
    }
}
