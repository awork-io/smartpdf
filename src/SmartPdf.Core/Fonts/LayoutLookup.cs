namespace SmartPdf.Core.Fonts;

/// <summary>A lookup with the subtables SmartPdf supports. Unsupported lookup types have none.</summary>
/// <param name="Flags">Lookup flags, which say what glyphs to skip.</param>
/// <param name="MarkFilteringSet">Mark glyph set used when flag 0x10 is set.</param>
/// <param name="Subtables">Subtables in the order they are tried.</param>
internal sealed record LayoutLookup(int Flags, int MarkFilteringSet, LayoutSubtable[] Subtables);
