using System.Globalization;
using System.Text;

namespace SmartPdf.Core.Content;

/// <summary>
/// Builds the <c>/ToUnicode</c> CMap that maps two-byte glyph codes back to UTF-16BE text.
/// </summary>
internal static class ToUnicodeCMap
{
    // Limit per bfchar or bfrange block from the CMap specification.
    private const int MaxBlockEntries = 100;

    internal static byte[] Create(IEnumerable<KeyValuePair<ushort, string>> glyphTexts)
    {
        var singles = new List<string>();
        var ranges = new List<string>();
        KeyValuePair<ushort, string>[] entries = [.. glyphTexts.OrderBy(static e => e.Key)];
        for (var start = 0; start < entries.Length;)
        {
            var end = start + 1;
            while (end < entries.Length && Continues(entries[start], entries[end - 1], entries[end]))
            {
                end++;
            }

            var (first, text) = entries[start];
            if (end - start > 1)
            {
                ranges.Add($"<{Code(first)}> <{Code(entries[end - 1].Key)}> <{Utf16(text)}>");
            }
            else
            {
                singles.Add($"<{Code(first)}> <{Utf16(text)}>");
            }

            start = end;
        }

        var cmap = new StringBuilder(
            "/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n"
            + "/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n"
            + "/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n"
            + "1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
        AppendBlocks(cmap, "bfchar", singles);
        AppendBlocks(cmap, "bfrange", ranges);
        cmap.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n");
        return Encoding.ASCII.GetBytes(cmap.ToString());
    }

    // A range may only vary the last byte of the source code and of a single UTF-16 code unit.
    private static bool Continues(
        KeyValuePair<ushort, string> first,
        KeyValuePair<ushort, string> previous,
        KeyValuePair<ushort, string> next) =>
        next.Key == previous.Key + 1
        && next.Key >> 8 == first.Key >> 8
        && previous.Value.Length == 1
        && next.Value.Length == 1
        && !char.IsSurrogate(previous.Value[0])
        && !char.IsSurrogate(next.Value[0])
        && next.Value[0] == previous.Value[0] + 1
        && next.Value[0] >> 8 == first.Value[0] >> 8;

    private static void AppendBlocks(StringBuilder cmap, string kind, List<string> lines)
    {
        foreach (var block in lines.Chunk(MaxBlockEntries))
        {
            cmap.Append(CultureInfo.InvariantCulture, $"{block.Length} begin{kind}\n");
            foreach (var line in block)
            {
                cmap.Append(line).Append('\n');
            }

            cmap.Append(CultureInfo.InvariantCulture, $"end{kind}\n");
        }
    }

    private static string Code(ushort glyphId) => glyphId.ToString("X4", CultureInfo.InvariantCulture);

    private static string Utf16(string text) => Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text));
}
