using System.Text;

namespace SmartPdf.Core.Text;

/// <summary>
/// The Unicode Bidirectional Algorithm (UAX #9): embedding levels and visual order of text that mixes
/// left-to-right and right-to-left scripts. It does not depend on fonts or PDF.
/// </summary>
public static class BidiAlgorithm
{
    /// <summary>Resolves the embedding levels of a text. Every paragraph separator starts a new paragraph.</summary>
    /// <param name="text">The text in logical order.</param>
    /// <param name="paragraphDirection">
    /// The paragraph direction, or <c>null</c> to take it from the first strong character of each paragraph.
    /// </param>
    public static BidiParagraph Analyze(string text, TextDirection? paragraphDirection = null)
    {
        ArgumentNullException.ThrowIfNull(text);

        var codePoints = new List<int>(text.Length);
        var classes = new List<BidiClass>(text.Length);
        for (var index = 0; index < text.Length;)
        {
            // An unpaired surrogate decodes as U+FFFD and consumes one code unit.
            Rune.DecodeFromUtf16(text.AsSpan(index), out var rune, out var length);
            codePoints.Add(rune.Value);
            classes.Add(ClassOf(rune.Value));
            index += length;
        }

        var points = codePoints.ToArray();
        var types = classes.ToArray();
        var levels = new byte[points.Length];
        var paragraphLevels = new byte[points.Length];
        int? given = paragraphDirection is { } direction ? (direction == TextDirection.RightToLeft ? 1 : 0) : null;
        var firstLevel = given ?? 0;
        for (var start = 0; start < points.Length;)
        {
            var end = Array.IndexOf(types, BidiClass.B, start);
            end = end < 0 ? points.Length : end + 1;
            var level = BidiResolver.Resolve(points.AsSpan(start, end - start), types.AsSpan(start, end - start), given, levels.AsSpan(start, end - start));
            paragraphLevels.AsSpan(start, end - start).Fill((byte)level);
            if (start == 0)
            {
                firstLevel = level;
            }

            start = end;
        }

        // Everything so far is per code point; the result is per UTF-16 code unit.
        var unitLevels = new byte[text.Length];
        var unitParagraphLevels = new byte[text.Length];
        var unitClasses = new BidiClass[text.Length];
        for (int index = 0, point = 0; index < text.Length; point++)
        {
            var length = points[point] > char.MaxValue ? 2 : 1;
            unitLevels.AsSpan(index, length).Fill(levels[point]);
            unitParagraphLevels.AsSpan(index, length).Fill(paragraphLevels[point]);
            unitClasses.AsSpan(index, length).Fill(types[point]);
            index += length;
        }

        return new BidiParagraph(text, firstLevel, unitLevels, unitParagraphLevels, unitClasses);
    }

    /// <summary>Gets the mirror image of a character for right-to-left text, such as <c>)</c> for <c>(</c>.</summary>
    /// <param name="codePoint">A Unicode code point.</param>
    /// <returns>The mirrored code point, or <paramref name="codePoint"/> when it has no mirror image.</returns>
    public static int Mirror(int codePoint) => BidiMirroringTable.Mirror(codePoint);

    /// <summary>Whether the text can have right-to-left parts; without one, all of it is level 0.</summary>
    internal static bool MayBeRightToLeft(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (ClassOf(rune.Value) is BidiClass.R or BidiClass.AL or BidiClass.RLE or BidiClass.RLO or BidiClass.RLI)
            {
                return true;
            }
        }

        return false;
    }

    internal static BidiClass ClassOf(int codePoint) => (BidiClass)BidiClassTable.Lookup(codePoint);
}
