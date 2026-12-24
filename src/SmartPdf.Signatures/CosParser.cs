using System.Buffers.Text;
using System.Globalization;
using SmartPdf.Core.Cos;

namespace SmartPdf.Signatures;

/// <summary>
/// Reads direct objects back into the COS model. It covers the syntax <see cref="CosWriter"/> emits, not all of PDF.
/// </summary>
internal ref struct CosParser(ReadOnlySpan<byte> data, int position)
{
    private readonly ReadOnlySpan<byte> _data = data;

    internal int Position { get; private set; } = position;

    /// <summary>Skips white space and consumes <paramref name="token"/> when it comes next.</summary>
    internal bool TryRead(ReadOnlySpan<byte> token)
    {
        SkipWhiteSpace();
        if (!_data[Position..].StartsWith(token))
        {
            return false;
        }

        Position += token.Length;
        return true;
    }

    internal void Expect(ReadOnlySpan<byte> token)
    {
        if (!TryRead(token))
        {
            throw Malformed();
        }
    }

    internal long ReadInteger()
    {
        SkipWhiteSpace();
        if (!Utf8Parser.TryParse(_data[Position..], out long value, out var length))
        {
            throw Malformed();
        }

        Position += length;
        return value;
    }

    internal CosObject ReadValue()
    {
        if (TryRead("<<"u8))
        {
            return ReadDictionary();
        }

        if (TryRead("<"u8))
        {
            return ReadHexString();
        }

        if (TryRead("("u8))
        {
            return ReadLiteralString();
        }

        if (TryRead("["u8))
        {
            var array = new CosArray();
            while (!TryRead("]"u8))
            {
                array.Add(ReadValue());
            }

            return array;
        }

        if (TryRead("/"u8))
        {
            return ReadName();
        }

        if (TryRead("true"u8))
        {
            return CosBoolean.True;
        }

        if (TryRead("false"u8))
        {
            return CosBoolean.False;
        }

        return TryRead("null"u8) ? CosNull.Instance : ReadNumberOrReference();
    }

    private static bool IsRegular(byte value) => !" \r\n\t\f\0()<>[]{}/%"u8.Contains(value);

    private static InvalidOperationException Malformed() => new("The revision is not in the form CosWriter writes.");

    private CosDictionary ReadDictionary()
    {
        var dictionary = new CosDictionary();
        while (!TryRead(">>"u8))
        {
            Expect("/"u8);
            var key = ReadName();
            dictionary[key] = ReadValue();
        }

        return dictionary;
    }

    private CosName ReadName()
    {
        var bytes = new List<byte>();
        while (Position < _data.Length && IsRegular(_data[Position]))
        {
            var value = _data[Position++];
            if (value == '#')
            {
                value = Convert.FromHexString([(char)_data[Position], (char)_data[Position + 1]])[0];
                Position += 2;
            }

            bytes.Add(value);
        }

        return new CosName(bytes.ToArray().AsSpan());
    }

    private CosString ReadHexString()
    {
        var length = _data[Position..].IndexOf((byte)'>');
        if (length < 0)
        {
            throw Malformed();
        }

        var bytes = new byte[length / 2];
        Convert.FromHexString(_data.Slice(Position, length), bytes, out _, out _);
        Position += length + 1;
        return new CosString(bytes, CosStringFormat.Hex);
    }

    // The writer escapes every parenthesis, so the first bare ")" ends the string.
    private CosString ReadLiteralString()
    {
        var bytes = new List<byte>();
        for (var value = _data[Position++]; value != ')'; value = _data[Position++])
        {
            if (value == '\\')
            {
                value = _data[Position++];
                switch (value)
                {
                    case (byte)'n':
                        value = (byte)'\n';
                        break;
                    case (byte)'r':
                        value = (byte)'\r';
                        break;
                    case (byte)'t':
                        value = (byte)'\t';
                        break;
                    case (byte)'b':
                        value = (byte)'\b';
                        break;
                    case (byte)'f':
                        value = (byte)'\f';
                        break;
                    case >= (byte)'0' and <= (byte)'7':
                        value = (byte)(((value - '0') << 6) | ((_data[Position] - '0') << 3) | (_data[Position + 1] - '0'));
                        Position += 2;
                        break;
                }
            }

            bytes.Add(value);
        }

        return new CosString(bytes.ToArray(), CosStringFormat.Literal);
    }

    private CosObject ReadNumberOrReference()
    {
        var start = Position;
        while (Position < _data.Length && IsRegular(_data[Position]))
        {
            Position++;
        }

        var token = _data[start..Position];
        if (token.Contains((byte)'.'))
        {
            return new CosReal(double.Parse(token, CultureInfo.InvariantCulture));
        }

        if (!long.TryParse(token, CultureInfo.InvariantCulture, out var number))
        {
            throw Malformed();
        }

        // "12 0 R" is a reference; anything else leaves the number on its own.
        var lookahead = new CosParser(_data, Position);
        lookahead.SkipWhiteSpace();
        if (Utf8Parser.TryParse(_data[lookahead.Position..], out int generation, out var length))
        {
            lookahead.Position += length;
            if (lookahead.TryRead("R"u8))
            {
                Position = lookahead.Position;
                return new CosIndirectReference(checked((int)number), generation);
            }
        }

        return new CosInteger(number);
    }

    private void SkipWhiteSpace()
    {
        while (Position < _data.Length && _data[Position] is (byte)' ' or (byte)'\n' or (byte)'\r')
        {
            Position++;
        }
    }
}
