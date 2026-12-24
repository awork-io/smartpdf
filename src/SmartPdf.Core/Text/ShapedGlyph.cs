namespace SmartPdf.Core.Text;

/// <summary>
/// One positioned glyph. Distances are in font design units.
/// </summary>
/// <param name="GlyphId">Glyph ID in the run's font.</param>
/// <param name="AdvanceX">Distance to the next glyph's origin.</param>
/// <param name="OffsetX">Horizontal shift of this glyph only.</param>
/// <param name="OffsetY">Vertical shift of this glyph only, positive is up.</param>
/// <param name="ClusterIndex">UTF-16 index in the run text of the cluster this glyph renders.</param>
public readonly record struct ShapedGlyph(ushort GlyphId, int AdvanceX, int OffsetX, int OffsetY, int ClusterIndex);
