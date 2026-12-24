using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Text;

/// <summary>
/// Composes the Arabic letters that Unicode also spells as a letter plus hamza or madda, because fonts draw
/// them as one glyph. HarfBuzz does the same.
/// </summary>
internal static class ArabicComposition
{
    /// <summary>Replaces each such pair by its letter, when the font has a glyph for it.</summary>
    /// <param name="codePoints">The characters in logical order.</param>
    /// <param name="clusters">The cluster of every character; a pair shares one.</param>
    /// <param name="font">The font to shape with.</param>
    internal static void Apply(List<int> codePoints, List<int> clusters, TrueTypeFont font)
    {
        var count = 0;
        for (var i = 0; i < codePoints.Count; i++)
        {
            if (count > 0 && Composed(codePoints[count - 1], codePoints[i]) is var composed and not 0 && font.GetGlyphId(composed) != 0)
            {
                codePoints[count - 1] = composed;
                continue;
            }

            (codePoints[count], clusters[count]) = (codePoints[i], clusters[i]);
            count++;
        }

        codePoints.RemoveRange(count, codePoints.Count - count);
        clusters.RemoveRange(count, clusters.Count - count);
    }

    private static int Composed(int letter, int mark) => (letter, mark) switch
    {
        (0x627, 0x653) => 0x622,
        (0x627, 0x654) => 0x623,
        (0x648, 0x654) => 0x624,
        (0x627, 0x655) => 0x625,
        (0x64A, 0x654) => 0x626,
        (0x6D5, 0x654) => 0x6C0,
        (0x6C1, 0x654) => 0x6C2,
        (0x6D2, 0x654) => 0x6D3,
        _ => 0,
    };
}
