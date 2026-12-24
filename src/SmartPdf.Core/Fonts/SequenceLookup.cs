namespace SmartPdf.Core.Fonts;

/// <summary>A lookup that a context applies to one of its matched glyphs.</summary>
/// <param name="Position">Index of the glyph within the matched input sequence.</param>
/// <param name="Lookup">Index in the lookup list.</param>
internal readonly record struct SequenceLookup(int Position, int Lookup);
