using System.Buffers;

namespace SmartPdf.Core.Content;

/// <summary>
/// Reads the tokens of a content stream that are not strings: names with their slash, numbers and operators. Strings,
/// comments, brackets and the data of inline images are skipped.
/// </summary>
internal ref struct ContentScanner(ReadOnlySpan<byte> content)
{
    private static readonly SearchValues<byte> Separators = SearchValues.Create("\0\t\n\f\r ()<>[]{}/%"u8);

    private readonly ReadOnlySpan<byte> _content = content;
    private int _position;

    internal bool TryRead(out ReadOnlySpan<byte> token)
    {
        while (_position < _content.Length)
        {
            switch (_content[_position])
            {
                case (byte)'%':
                    var end = _content[_position..].IndexOfAny((byte)'\n', (byte)'\r');
                    _position = end < 0 ? _content.Length : _position + end;
                    break;
                case (byte)'(':
                    _position = SkipLiteralString(_position);
                    break;
                case (byte)'<' when _position + 1 < _content.Length && _content[_position + 1] == '<':
                    _position += 2;
                    break;
                case (byte)'<':
                    var close = _content[_position..].IndexOf((byte)'>');
                    _position = close < 0 ? _content.Length : _position + close + 1;
                    break;
                case (byte)'/':
                    var after = EndOfToken(_position + 1);
                    token = _content[_position..after];
                    _position = after;
                    return true;
                case var b when Separators.Contains(b):
                    _position++;
                    break;
                default:
                    var next = EndOfToken(_position);
                    token = _content[_position..next];
                    _position = token.SequenceEqual("ID"u8) ? SkipInlineImage(next) : next;
                    return true;
            }
        }

        token = default;
        return false;
    }

    private readonly int EndOfToken(int start)
    {
        var length = _content[start..].IndexOfAny(Separators);
        return length < 0 ? _content.Length : start + length;
    }

    private readonly int SkipLiteralString(int start)
    {
        var nesting = 0;
        for (var i = start; i < _content.Length; i++)
        {
            if (_content[i] == '\\')
            {
                i++;
            }
            else if (_content[i] == '(')
            {
                nesting++;
            }
            else if (_content[i] == ')' && --nesting == 0)
            {
                return i + 1;
            }
        }

        return _content.Length;
    }

    // The data of an inline image is binary and ends with EI between separators.
    private readonly int SkipInlineImage(int start)
    {
        for (var i = start + 1; i + 2 <= _content.Length; i++)
        {
            if (_content[i] == 'E' && _content[i + 1] == 'I' && Separators.Contains(_content[i - 1])
                && (i + 2 == _content.Length || Separators.Contains(_content[i + 2])))
            {
                return i + 2;
            }
        }

        return _content.Length;
    }
}
