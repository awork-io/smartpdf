namespace SmartPdf.Core.Fonts;

/// <summary>One ligature of a <see cref="LigatureSubstitution"/>.</summary>
/// <param name="GlyphId">The ligature glyph.</param>
/// <param name="Components">The glyphs that follow the first component.</param>
internal sealed record Ligature(ushort GlyphId, ushort[] Components);
