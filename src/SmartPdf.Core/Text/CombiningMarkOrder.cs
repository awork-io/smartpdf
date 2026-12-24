namespace SmartPdf.Core.Text;

/// <summary>
/// Puts combining marks in one order before shaping, so that canonically equivalent text shapes the same.
/// Like HarfBuzz, it moves the Arabic shadda, the Arabic hamza marks and the Hebrew dots before the vowels.
/// </summary>
internal static class CombiningMarkOrder
{
    /// <summary>Sorts every sequence of combining marks by class; marks of one class keep their order.</summary>
    internal static void Apply(Span<int> codePoints)
    {
        for (var start = 0; start < codePoints.Length;)
        {
            if (ClassOf(codePoints[start]) == 0)
            {
                start++;
                continue;
            }

            var end = start + 1;
            while (end < codePoints.Length && ClassOf(codePoints[end]) != 0)
            {
                end++;
            }

            if (end - start > 1)
            {
                int[] sorted = [.. codePoints[start..end].ToArray().OrderBy(ClassOf)];
                sorted.CopyTo(codePoints[start..]);
                MoveModifierMarks(codePoints[start..end]);
            }

            start = end;
        }
    }

    // Unicode Technical Report 53: a hamza or similar mark that leads its class, below (220) or above (230)
    // the letter, goes before the vowel marks.
    private static void MoveModifierMarks(Span<int> marks)
    {
        var first = 0;
        var index = 0;
        foreach (var combiningClass in (ReadOnlySpan<int>)[220, 230])
        {
            while (index < marks.Length && ClassOf(marks[index]) < combiningClass)
            {
                index++;
            }

            var end = index;
            while (end < marks.Length && ClassOf(marks[end]) == combiningClass && IsModifierMark(marks[end]))
            {
                end++;
            }

            if (end == index)
            {
                continue;
            }

            int[] moved = [.. marks[index..end]];
            marks[first..index].CopyTo(marks[(first + moved.Length)..]);
            moved.CopyTo(marks[first..]);
            first += moved.Length;
            index = end;
        }
    }

    private static bool IsModifierMark(int codePoint) =>
        codePoint is 0x654 or 0x655 or 0x658 or 0x6DC or 0x6E3 or 0x6E7 or 0x6E8
            or 0x8CA or 0x8CB or 0x8CD or 0x8CE or 0x8CF or 0x8D3 or 0x8F3;

    // Canonical_Combining_Class, with the Hebrew and Arabic classes renumbered as HarfBuzz does.
    private static int ClassOf(int codePoint) => CombiningClassTable.Lookup(codePoint) switch
    {
        10 => 22,
        11 => 15,
        12 => 16,
        13 => 17,
        14 => 23,
        15 => 18,
        16 => 19,
        17 => 20,
        18 => 21,
        19 => 14,
        20 => 24,
        21 => 12,
        22 => 25,
        23 => 13,
        24 => 10,
        25 => 11,
        27 => 28,
        28 => 29,
        29 => 30,
        30 => 31,
        31 => 32,
        32 => 33,
        33 => 27,
        var other => other,
    };
}
