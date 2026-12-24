using System.Globalization;

namespace SmartPdf.Svg.Parsing;

/// <summary>
/// Reads the compact number lists of SVG, where <c>1-2</c> and <c>.5.5</c> are two numbers each.
/// </summary>
internal ref struct SvgNumberScanner(ReadOnlySpan<char> text)
{
    // Coordinates beyond this are treated as invalid; no real drawing needs them.
    internal const double Limit = 1e7;

    private readonly ReadOnlySpan<char> _text = text;
    private int _position;

    /// <summary>Gets a value indicating whether only separators are left.</summary>
    internal bool AtEnd
    {
        get
        {
            SkipSeparators();
            return _position >= _text.Length;
        }
    }

    /// <summary>Gets the text that has not been read.</summary>
    internal readonly ReadOnlySpan<char> Rest => _text[_position..];

    /// <summary>Gets the next character that is not a separator, or 0 at the end.</summary>
    internal char Peek() => AtEnd ? '\0' : _text[_position];

    internal char Take()
    {
        var next = Peek();
        if (next != '\0')
        {
            _position++;
        }

        return next;
    }

    internal bool TryReadNumber(out double value)
    {
        value = 0;
        SkipSeparators();
        var end = _position;
        if (end < _text.Length && _text[end] is '+' or '-')
        {
            end++;
        }

        var digits = SkipDigits(ref end);
        if (end < _text.Length && _text[end] == '.')
        {
            end++;
            digits += SkipDigits(ref end);
        }

        if (digits == 0)
        {
            return false;
        }

        // "e" only starts an exponent when digits follow; "1em" is a length.
        if (end < _text.Length && _text[end] is 'e' or 'E')
        {
            var exponent = end + 1;
            if (exponent < _text.Length && _text[exponent] is '+' or '-')
            {
                exponent++;
            }

            if (SkipDigits(ref exponent) > 0)
            {
                end = exponent;
            }
        }

        if (!double.TryParse(_text[_position..end], NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || !(Math.Abs(value) <= Limit))
        {
            return false;
        }

        _position = end;
        return true;
    }

    /// <summary>Reads an arc flag, which may follow the previous value without a separator.</summary>
    internal bool TryReadFlag(out bool flag)
    {
        var next = Peek();
        flag = next == '1';
        if (next is not ('0' or '1'))
        {
            return false;
        }

        _position++;
        return true;
    }

    private readonly int SkipDigits(ref int position)
    {
        var start = position;
        while (position < _text.Length && char.IsAsciiDigit(_text[position]))
        {
            position++;
        }

        return position - start;
    }

    private void SkipSeparators()
    {
        while (_position < _text.Length && (_text[_position] == ',' || char.IsWhiteSpace(_text[_position])))
        {
            _position++;
        }
    }
}
