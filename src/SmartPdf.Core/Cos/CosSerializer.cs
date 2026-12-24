using System.Buffers;
using System.Globalization;
using System.Text;

namespace SmartPdf.Core.Cos;

/// <summary>
/// Writes direct object syntax (ISO 32000 §7.3).
/// </summary>
internal sealed class CosSerializer(IBufferWriter<byte> output, ICosObjectTransform? transform, CosIndirectReference? owner)
{
    private static readonly SearchValues<byte> EscapedInNames = SearchValues.Create("()<>[]{}/%#"u8);

    /// <summary>Called instead of writing a placeholder; the writer decides where it goes.</summary>
    internal Action<CosPlaceholder>? PlaceholderWriter { get; init; }

    internal void Write(CosObject value)
    {
        switch (value)
        {
            case CosNull:
                output.Write("null"u8);
                break;
            case CosBoolean boolean:
                output.Write(boolean.Value ? "true"u8 : "false"u8);
                break;
            case CosInteger integer:
                WriteInteger(integer.Value);
                break;
            case CosReal real:
                WriteReal(real.Value);
                break;
            case CosName name:
                WriteName(name);
                break;
            case CosString text:
                WriteString(text);
                break;
            case CosArray array:
                WriteArray(array);
                break;
            case CosDictionary dictionary:
                WriteDictionary(dictionary);
                break;
            case CosIndirectReference reference:
                WriteInteger(reference.ObjectNumber);
                output.Write(" "u8);
                WriteInteger(reference.Generation);
                output.Write(" R"u8);
                break;
            case CosPlaceholder placeholder when PlaceholderWriter is not null:
                PlaceholderWriter(placeholder);
                break;
            default:
                // Only streams and misplaced placeholders remain in the closed hierarchy.
                throw new InvalidOperationException($"{value.GetType().Name} cannot be written as a direct object.");
        }
    }

    internal void WriteInteger(long value)
    {
        var span = output.GetSpan(20);
        value.TryFormat(span, out var written, default, CultureInfo.InvariantCulture);
        output.Advance(written);
    }

    private void WriteReal(double value)
    {
        // PDF has no exponent notation. The "#" digits cover small values such as 1e-7 without padding.
        var text = value == 0 ? "0" : value.ToString("0.##############################", CultureInfo.InvariantCulture);
        Encoding.ASCII.GetBytes(text, output);
    }

    private void WriteName(CosName name)
    {
        WriteByte((byte)'/');
        foreach (var b in name.Bytes)
        {
            if (b is >= (byte)'!' and <= (byte)'~' && !EscapedInNames.Contains(b))
            {
                WriteByte(b);
            }
            else
            {
                WriteByte((byte)'#');
                WriteHexByte(b);
            }
        }
    }

    private void WriteString(CosString text)
    {
        var bytes = text.Bytes;
        if (transform is not null && owner is not null)
        {
            bytes = transform.TransformString(owner, bytes);
        }

        var hex = text.Format == CosStringFormat.Hex
            || (text.Format == CosStringFormat.Auto && bytes.Span.ContainsAnyExceptInRange((byte)0x00, (byte)0x7F));

        if (hex)
        {
            WriteByte((byte)'<');
            foreach (var b in bytes.Span)
            {
                WriteHexByte(b);
            }

            WriteByte((byte)'>');
            return;
        }

        WriteByte((byte)'(');
        foreach (var b in bytes.Span)
        {
            switch (b)
            {
                case (byte)'(' or (byte)')' or (byte)'\\':
                    WriteEscape(b);
                    break;
                case (byte)'\n':
                    WriteEscape((byte)'n');
                    break;
                case (byte)'\r':
                    WriteEscape((byte)'r');
                    break;
                case (byte)'\t':
                    WriteEscape((byte)'t');
                    break;
                case (byte)'\b':
                    WriteEscape((byte)'b');
                    break;
                case (byte)'\f':
                    WriteEscape((byte)'f');
                    break;
                case >= (byte)' ' and <= (byte)'~':
                    WriteByte(b);
                    break;
                default:
                    WriteEscape((byte)('0' + (b >> 6)));
                    WriteByte((byte)('0' + ((b >> 3) & 7)));
                    WriteByte((byte)('0' + (b & 7)));
                    break;
            }
        }

        WriteByte((byte)')');
    }

    private void WriteArray(CosArray array)
    {
        WriteByte((byte)'[');
        for (var i = 0; i < array.Count; i++)
        {
            if (i > 0)
            {
                WriteByte((byte)' ');
            }

            Write(array[i]);
        }

        WriteByte((byte)']');
    }

    private void WriteDictionary(CosDictionary dictionary)
    {
        output.Write("<<"u8);
        foreach (var (key, value) in dictionary)
        {
            WriteByte((byte)' ');
            WriteName(key);
            WriteByte((byte)' ');
            Write(value);
        }

        output.Write(" >>"u8);
    }

    private void WriteEscape(byte value)
    {
        WriteByte((byte)'\\');
        WriteByte(value);
    }

    private void WriteHexByte(byte value)
    {
        var digits = "0123456789ABCDEF"u8;
        WriteByte(digits[value >> 4]);
        WriteByte(digits[value & 0xF]);
    }

    private void WriteByte(byte value)
    {
        output.GetSpan(1)[0] = value;
        output.Advance(1);
    }
}
