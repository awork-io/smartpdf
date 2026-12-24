using SmartPdf.Core.Text;

namespace SmartPdf.Tests.Text;

/// <summary>Writes runs the way <c>hb-shape --no-glyph-names</c> does: <c>gid=cluster@x,y+advance</c>.</summary>
internal static class ShapedRunText
{
    /// <summary>Clusters are UTF-16 indices; <c>hb-shape</c> counts code points, which is the same without surrogates.</summary>
    internal static string Of(GlyphRun run) => "[" + string.Join('|', run.Glyphs.Select(static g =>
    {
        var offset = g is { OffsetX: 0, OffsetY: 0 } ? string.Empty : $"@{g.OffsetX},{g.OffsetY}";
        return $"{g.GlyphId}={g.ClusterIndex}{offset}+{g.AdvanceX}";
    })) + "]";
}
