using SmartPdf.Core.Content;

namespace SmartPdf.Core.Document;

/// <summary>
/// How many <c>q</c> before and <c>Q</c> after a content stream keep its graphics state to itself, even if its own
/// operators are unbalanced.
/// </summary>
internal static class ContentStateBalance
{
    // Well beyond the nesting that readers accept, so that hostile content cannot multiply.
    private const int Limit = 64;

    internal static (int Saves, int Restores) Measure(ReadOnlySpan<byte> content)
    {
        var depth = 0;
        var lowest = 0;
        var scanner = new ContentScanner(content);
        while (scanner.TryRead(out var token))
        {
            if (token.SequenceEqual("q"u8))
            {
                depth++;
            }
            else if (token.SequenceEqual("Q"u8))
            {
                lowest = Math.Min(lowest, --depth);
            }
        }

        return (Math.Min(1 - lowest, Limit), Math.Min(1 + depth - lowest, Limit));
    }
}
