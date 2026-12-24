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

    /// <summary>The positional form of a cursive letter.</summary>
    internal JoiningForm Form { get; init; }

    /// <summary>Whether the character is a joiner or bidirectional control, which is not shown.</summary>
    internal bool IsInvisible { get; init; }

    /// <summary>Identifies the ligature this glyph is, or in which this mark was skipped; 0 for neither.</summary>
    internal int LigatureId { get; set; }

    /// <summary>The ligature component a skipped mark follows, counted from 1; 0 for other glyphs.</summary>
    internal int LigatureComponent { get; set; }

    /// <summary>The index of the glyph this mark is attached to, or -1.</summary>
    internal int AttachedTo { get; set; } = -1;
}
