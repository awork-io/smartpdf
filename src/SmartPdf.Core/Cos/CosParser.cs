using System.Buffers;
using System.Globalization;

namespace SmartPdf.Core.Cos;

/// <summary>
/// Lexer and parser for the object syntax of ISO 32000 §7.2 and §7.3.
/// </summary>
internal ref struct CosParser(ReadOnlySpan<byte> data, int position = 0)
{
    private static readonly SearchValues<byte> NotRegular = SearchValues.Create("\0\t\n\f\r ()<>[]{}/%"u8);
    private static readonly SearchValues<byte> Digits = SearchValues.Create("0123456789"u8);
    private static readonly SearchValues<byte> NumberCharacters = SearchValues.Create("+-.0123456789"u8);

    private readonly ReadOnlySpan<byte> _data = data;
    private int _values;

    internal int Position { get; set; } = position;

    /// <summary>Reads one direct object. An indirect reference counts as one.</summary>
    internal CosObject ReadValue() => ReadValue(0);

    /// <summary>Consumes <paramref name="keyword"/> when it is the next token.</summary>
    internal bool TryRead(ReadOnlySpan<byte> keyword)
    {
        SkipWhiteSpace();
        var rest = _data[Position..];
        if (!rest.StartsWith(keyword) || (rest.Length > keyword.Length && !NotRegular.Contains(rest[keyword.Length])))
        {
            return false;
        }

        Position += keyword.Length;
        return true;
    }

    internal void Expect(ReadOnlySpan<byte> keyword)
    {
        if (!TryRead(keyword))
        {
            throw Error($"Expected '{System.Text.Encoding.ASCII.GetString(keyword)}'");
        }
    }

    /// <summary>Reads an unsigned integer, as used by object headers and cross-reference tables.</summary>
    internal long ReadInteger() =>
        TryReadInteger(out var value) ? value : throw Error("Expected an unsigned integer");

    internal bool TryReadInteger(out long value)
    {
        SkipWhiteSpace();
        var token = PeekToken();
        if (token.IsEmpty
            || token.ContainsAnyExcept(Digits)
            || !long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out value))
        {
            value = 0;
            return false;
        }

        Position += token.Length;
        return true;
    }

    /// <summary>Consumes the end of line that separates the <c>stream</c> keyword from the data.</summary>
    internal void SkipStreamEndOfLine()
    {
        if (Position < _data.Length && _data[Position] == '\r')
        {
            Position++;
            if (Position < _data.Length && _data[Position] == '\n')
            {
                Position++;
            }
        }
        else if (Position < _data.Length && _data[Position] == '\n')
        {
            Position++;
        }
        else
        {
            throw Error("The 'stream' keyword needs an end of line");
        }
    }

    internal void SkipWhiteSpace()
    {
        while (Position < _data.Length)
        {
            var value = _data[Position];
            if (value is 0 or (byte)'\t' or (byte)'\n' or (byte)'\f' or (byte)'\r' or (byte)' ')
            {
                Position++;
            }
            else if (value == '%')
            {
                var end = _data[Position..].IndexOfAny((byte)'\n', (byte)'\r');
                Position = end < 0 ? _data.Length : Position + end;
            }
            else
            {
                return;
            }
        }
    }

    private readonly ReadOnlySpan<byte> PeekToken()
    {
        var rest = _data[Position..];
        var length = rest.IndexOfAny(NotRegular);
        return length < 0 ? rest : rest[..length];
    }

    private readonly CosFormatException Error(string what) => new($"{what} at byte {Position}.");

    private CosObject ReadValue(int depth)
    {
        if (++_values > CosLimits.MaxValuesPerObject)
        {
            throw Error("The object holds too many values");
        }

        SkipWhiteSpace();
        if (Position >= _data.Length)
        {
            throw Error("Unexpected end of data");
        }

        switch (_data[Position])
        {
            case (byte)'/':
                return ReadName();
            case (byte)'(':
                return ReadLiteralString();
            case (byte)'<':
                return Position + 1 < _data.Length && _data[Position + 1] == '<' ? ReadDictionary(depth + 1) : ReadHexString();
            case (byte)'[':
                return ReadArray(depth + 1);
            case var first when NumberCharacters.Contains(first):
                return ReadNumberOrReference();
        }

        if (TryRead("true"u8))
        {
            return CosBoolean.True;
        }

        if (TryRead("false"u8))
        {
            return CosBoolean.False;
        }

        return TryRead("null"u8) ? CosNull.Instance : throw Error("Unknown keyword or character");
    }

    private CosArray ReadArray(int depth)
    {
        ThrowIfTooDeep(depth);
        Position++;
        var array = new CosArray();
        while (true)
        {
            SkipWhiteSpace();
            if (Position < _data.Length && _data[Position] == ']')
            {
                Position++;
                return array;
            }

            array.Add(ReadValue(depth));
        }
    }

    private CosDictionary ReadDictionary(int depth)
    {
        ThrowIfTooDeep(depth);
        Position += 2;
        var dictionary = new CosDictionary();
        while (true)
        {
            SkipWhiteSpace();
            if (_data[Position..].StartsWith(">>"u8))
            {
                Position += 2;
                return dictionary;
            }

            if (Position >= _data.Length || _data[Position] != '/')
            {
                throw Error("Expected a name as dictionary key");
            }

            var key = ReadName();
            var value = ReadValue(depth);

            // §7.3.7: an entry with a null value is the same as no entry.
            if (value is CosNull)
            {
                dictionary.Remove(key);
            }
            else
            {
                dictionary[key] = value;
            }
        }
    }

    private readonly void ThrowIfTooDeep(int depth)
    {
        if (depth > CosLimits.MaxDepth)
        {
            throw Error("Arrays and dictionaries are nested too deeply");
        }
    }

    private CosName ReadName()
    {
        Position++;
        var token = PeekToken();
        Position += token.Length;
        if (!token.Contains((byte)'#'))
        {
            // NUL is white space, so it cannot be part of the token.
            return new CosName(token);
        }

        var bytes = new byte[token.Length];
        var length = 0;
        for (var i = 0; i < token.Length; i++)
        {
            var value = token[i];

            // A '#' without two hex digits is kept, as PDF 1.0 and 1.1 wrote it.
            if (value == '#' && i + 2 < token.Length && HexValue(token[i + 1]) >= 0 && HexValue(token[i + 2]) >= 0)
            {
                value = (byte)((HexValue(token[i + 1]) << 4) | HexValue(token[i + 2]));
                i += 2;
            }

            bytes[length++] = value;
        }

        var name = bytes.AsSpan(0, length);
        return name.Contains((byte)0) ? throw Error("A name contains NUL") : new CosName(name);
    }

    private static int HexValue(byte value) => value switch
    {
        >= (byte)'0' and <= (byte)'9' => value - '0',
        >= (byte)'A' and <= (byte)'F' => value - 'A' + 10,
        >= (byte)'a' and <= (byte)'f' => value - 'a' + 10,
        _ => -1,
    };

    private CosString ReadLiteralString()
    {
        Position++;
        var bytes = new ArrayBufferWriter<byte>();
        var open = 1;
        while (Position < _data.Length)
        {
            var value = _data[Position++];
            switch (value)
            {
                case (byte)'(':
                    open++;
                    break;
                case (byte)')' when --open == 0:
                    return new CosString(bytes.WrittenSpan.ToArray(), CosStringFormat.Literal);
                case (byte)'\r':
                    // §7.3.4.2: every unescaped end of line reads as one line feed.
                    SkipLineFeed();
                    value = (byte)'\n';
                    break;
                case (byte)'\\' when Position < _data.Length:
                    if (!TryReadEscape(out value))
                    {
                        continue;
                    }

                    break;
            }

            bytes.GetSpan(1)[0] = value;
            bytes.Advance(1);
        }

        throw Error("Unterminated string");
    }

    // Reads what follows a backslash. A backslash before an end of line continues the line and adds nothing.
    private bool TryReadEscape(out byte value)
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
            case (byte)'\n':
                return false;
            case (byte)'\r':
                SkipLineFeed();
                return false;
            case >= (byte)'0' and <= (byte)'7':
                var code = value - '0';
                for (var i = 0; i < 2 && Position < _data.Length && _data[Position] is >= (byte)'0' and <= (byte)'7'; i++)
                {
                    code = (code << 3) | (_data[Position++] - '0');
                }

                // High-order overflow is ignored.
                value = (byte)code;
                break;
        }

        return true;
    }

    private void SkipLineFeed()
    {
        if (Position < _data.Length && _data[Position] == '\n')
        {
            Position++;
        }
    }

    private CosString ReadHexString()
    {
        Position++;
        var length = _data[Position..].IndexOf((byte)'>');
        if (length < 0)
        {
            throw Error("Unterminated hexadecimal string");
        }

        var bytes = new byte[(length + 1) / 2];
        var digits = 0;
        foreach (var value in _data.Slice(Position, length))
        {
            var digit = HexValue(value);
            if (digit >= 0)
            {
                // An odd final digit is followed by an assumed zero.
                bytes[digits / 2] |= (byte)(digits % 2 == 0 ? digit << 4 : digit);
                digits++;
            }
            else if (value is not (0 or (byte)'\t' or (byte)'\n' or (byte)'\f' or (byte)'\r' or (byte)' '))
            {
                throw Error("Invalid character in a hexadecimal string");
            }
        }

        Position += length + 1;
        return new CosString(bytes.AsMemory(0, (digits + 1) / 2), CosStringFormat.Hex);
    }

    private CosObject ReadNumberOrReference()
    {
        var token = PeekToken();
        if (token.ContainsAnyExcept(NumberCharacters) || !token.ContainsAny(Digits))
        {
            throw Error("Invalid number");
        }

        if (!token.Contains((byte)'.')
            && long.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
        {
            Position += token.Length;
            return token[0] is >= (byte)'0' and <= (byte)'9' && TryReadReference(integer) is { } reference
                ? reference
                : new CosInteger(integer);
        }

        // Also reached by integers beyond 64 bits. PDF has no exponent notation.
        if (!double.TryParse(token, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var real)
            || !double.IsFinite(real))
        {
            throw Error("Invalid number");
        }

        Position += token.Length;
        return new CosReal(real);
    }

    // "12 0 R" is a reference; otherwise the number stands alone and nothing more is consumed.
    private CosObject? TryReadReference(long number)
    {
        var afterNumber = Position;
        if (!TryReadInteger(out var generation) || !TryRead("R"u8))
        {
            Position = afterNumber;
            return null;
        }

        // A reference to a number no object can have is a reference to an undefined object: null.
        return number is >= 1 and <= CosIndirectReference.MaxObjectNumber && generation <= ushort.MaxValue
            ? new CosIndirectReference((int)number, (int)generation)
            : CosNull.Instance;
    }
}
