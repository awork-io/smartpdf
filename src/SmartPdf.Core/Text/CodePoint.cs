namespace SmartPdf.Core.Text;

/// <summary>Reads code points from UTF-16 text.</summary>
internal static class CodePoint
{
    /// <summary>Gets the code point at an index. An unpaired surrogate is its own code point.</summary>
    internal static int At(string text, int index, out int length)
    {
        var first = text[index];
        if (char.IsHighSurrogate(first) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            length = 2;
            return char.ConvertToUtf32(first, text[index + 1]);
        }

        length = 1;
        return first;
    }
}
