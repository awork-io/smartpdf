using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Text;

/// <summary>
/// The result of shaping: positioned glyphs in visual order plus the text they render.
/// </summary>
public sealed class GlyphRun
{
    private readonly int[] _clusterStarts;

    /// <summary>Creates a glyph run.</summary>
    /// <param name="text">The shaped text.</param>
    /// <param name="font">The font the glyph IDs belong to.</param>
    /// <param name="glyphs">Glyphs in visual order.</param>
    /// <exception cref="ArgumentException">A glyph ID or cluster index is out of range.</exception>
    public GlyphRun(string text, TrueTypeFont font, IEnumerable<ShapedGlyph> glyphs)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(glyphs);

        ShapedGlyph[] copy = [.. glyphs];
        foreach (var glyph in copy)
        {
            if (glyph.GlyphId >= font.GlyphCount || glyph.ClusterIndex < 0 || glyph.ClusterIndex >= text.Length)
            {
                throw new ArgumentException($"{glyph} does not fit the font and text.", nameof(glyphs));
            }
        }

        Text = text;
        Font = font;
        Glyphs = copy;
        _clusterStarts = [.. copy.Select(static g => g.ClusterIndex).Distinct().Order()];
    }

    /// <summary>Gets the shaped text.</summary>
    public string Text { get; }

    /// <summary>Gets the font the glyph IDs belong to.</summary>
    public TrueTypeFont Font { get; }

    /// <summary>Gets the glyphs in visual order.</summary>
    public IReadOnlyList<ShapedGlyph> Glyphs { get; }

    /// <summary>Gets the text of a cluster: from its start to the next cluster's start.</summary>
    /// <param name="clusterIndex">A <see cref="ShapedGlyph.ClusterIndex"/> of this run.</param>
    public string GetClusterText(int clusterIndex)
    {
        var position = Array.BinarySearch(_clusterStarts, clusterIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(position, nameof(clusterIndex));
        var end = position + 1 < _clusterStarts.Length ? _clusterStarts[position + 1] : Text.Length;
        return Text[clusterIndex..end];
    }
}
