using System.Numerics;

namespace SmartPdf.Core.Fonts;

/// <summary>A <c>GPOS</c> adjustment. Vertical advances and device tables are not used.</summary>
/// <param name="XPlacement">Horizontal shift of the glyph.</param>
/// <param name="YPlacement">Vertical shift of the glyph.</param>
/// <param name="XAdvance">Change of the advance width.</param>
internal readonly record struct ValueRecord(short XPlacement, short YPlacement, short XAdvance)
{
    /// <summary>Gets the size in bytes of a record with a value format.</summary>
    internal static int Size(int format) => 2 * BitOperations.PopCount((uint)format & 0xFF);

    /// <summary>Reads a record; only the fields named by the value format are present.</summary>
    internal static ValueRecord Read(ReadOnlyMemory<byte> data, int offset, int format)
    {
        short Next(int flag)
        {
            if ((format & flag) == 0)
            {
                return 0;
            }

            var value = FontData.Int16(data, offset);
            offset += 2;
            return value;
        }

        var xPlacement = Next(0x1);
        var yPlacement = Next(0x2);
        return new ValueRecord(xPlacement, yPlacement, Next(0x4));
    }
}
