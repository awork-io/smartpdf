namespace SmartPdf.Core.Fonts;

/// <summary>A mark's class and its attachment point.</summary>
/// <param name="Class">Selects the anchor of the glyph the mark attaches to.</param>
/// <param name="Anchor">The point of the mark that is put on that anchor.</param>
internal readonly record struct MarkRecord(int Class, Anchor Anchor);
