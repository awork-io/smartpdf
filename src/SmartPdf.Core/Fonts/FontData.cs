using System.Buffers.Binary;

namespace SmartPdf.Core.Fonts;

/// <summary>
/// Bounds-checked big-endian reads. Every failure is an <see cref="InvalidDataException"/>,
/// which <see cref="TrueTypeFont.TryParse"/> turns into an error message.
/// </summary>
internal static class FontData
{
    internal static ReadOnlyMemory<byte> Slice(ReadOnlyMemory<byte> data, long offset, long length, string what) =>
        offset >= 0 && length >= 0 && offset + length <= data.Length
            ? data.Slice((int)offset, (int)length)
            : throw new InvalidDataException($"The {what} is truncated.");

    internal static ushort UInt16(ReadOnlyMemory<byte> data, int offset) => BinaryPrimitives.ReadUInt16BigEndian(data.Span[offset..]);

    internal static short Int16(ReadOnlyMemory<byte> data, int offset) => BinaryPrimitives.ReadInt16BigEndian(data.Span[offset..]);

    internal static uint UInt32(ReadOnlyMemory<byte> data, int offset) => BinaryPrimitives.ReadUInt32BigEndian(data.Span[offset..]);
}
