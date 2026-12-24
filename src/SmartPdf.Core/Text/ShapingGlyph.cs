namespace SmartPdf.Core.Text;

/// <summary>One glyph while lookups change it. Distances are in font design units.</summary>
internal sealed class ShapingGlyph(ushort glyphId, int cluster, bool isCombining)
{
    internal ushort GlyphId { get; set; } = glyphId;

    internal int Cluster { get; set; } = cluster;

    /// <summary>Whether the character is a combining mark. Used when the font has no glyph classes.</summary>
    internal bool IsCombining { get; } = isCombining;

    internal int AdvanceX { get; set; }

    internal int OffsetX { get; set; }

    internal int OffsetY { get; set; }
}
