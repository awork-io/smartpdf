namespace SmartPdf.Core.Fonts;

/// <summary>One lookup subtable.</summary>
/// <param name="coverage">The glyphs the subtable applies to; for pairs and ligatures, the first glyph.</param>
internal abstract class LayoutSubtable(CoverageTable coverage)
{
    internal CoverageTable Coverage { get; } = coverage;
}
