using System.Buffers;

namespace SmartPdf.Core.Document;

/// <summary>
/// How many <c>q</c> before and <c>Q</c> after a content stream keep its graphics state to itself, even if its own
/// operators are unbalanced.
/// </summary>
internal static class ContentStateBalance
{
    // Well beyond the nesting that readers accept, so that hostile content cannot multiply.
    private const int Limit = 64;

    private static readonly SearchValues<byte> Separators = SearchValues.Create("\0\t\n\f\r ()<>[]{}/%"u8);

    internal static (int Saves, int Restores) Measure(ReadOnlySpan<byte> content)
    {
        var depth = 0;
        var lowest = 0;
        for (var i = 0; i < content.Length;)
        {
            switch (content[i])
            {
                case (byte)'%':
                    var end = content[i..].IndexOfAny((byte)'\n', (byte)'\r');
                    i = end < 0 ? content.Length : i + end;
                    break;
                case (byte)'(':
                    i = SkipLiteralString(content, i);
                    break;
                case (byte)'<' when i + 1 < content.Length && content[i + 1] == '<':
                    i += 2;
                    break;
                case (byte)'<':
                    var close = content[i..].IndexOf((byte)'>');
                    i = close < 0 ? content.Length : i + close + 1;
                    break;
                case (byte)'/':
                    i = EndOfToken(content, i + 1);
                    break;
                case var b when Separators.Contains(b):
                    i++;
                    break;
                default:
                    var next = EndOfToken(content, i);
                    var token = content[i..next];
                    if (token.SequenceEqual("q"u8))
                    {
                        depth++;
                    }
                    else if (token.SequenceEqual("Q"u8))
                    {
                        lowest = Math.Min(lowest, --depth);
                    }
                    else if (token.SequenceEqual("ID"u8))
                    {
                        next = SkipInlineImage(content, next);
                    }

                    i = next;
                    break;
            }
        }

        return (Math.Min(1 - lowest, Limit), Math.Min(1 + depth - lowest, Limit));
    }

    private static int EndOfToken(ReadOnlySpan<byte> content, int start)
    {
        var length = content[start..].IndexOfAny(Separators);
        return length < 0 ? content.Length : start + length;
    }

    private static int SkipLiteralString(ReadOnlySpan<byte> content, int start)
    {
        var nesting = 0;
        for (var i = start; i < content.Length; i++)
        {
            if (content[i] == '\\')
            {
                i++;
            }
            else if (content[i] == '(')
            {
                nesting++;
            }
            else if (content[i] == ')' && --nesting == 0)
            {
                return i + 1;
            }
        }

        return content.Length;
    }

    // The data of an inline image is binary and ends with EI between separators.
    private static int SkipInlineImage(ReadOnlySpan<byte> content, int start)
    {
        for (var i = start + 1; i + 2 <= content.Length; i++)
        {
            if (content[i] == 'E' && content[i + 1] == 'I' && Separators.Contains(content[i - 1])
                && (i + 2 == content.Length || Separators.Contains(content[i + 2])))
            {
                return i + 2;
            }
        }

        return content.Length;
    }
}
