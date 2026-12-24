namespace SmartPdf.Core.Fonts;

/// <summary>
/// One Font DICT of a CFF font with its Private DICT and local subroutines. A name-keyed font has exactly one.
/// </summary>
/// <param name="Entries">The Font DICT.</param>
/// <param name="Private">The Private DICT.</param>
/// <param name="LocalSubrs">The local subroutines; empty when the font has none.</param>
internal sealed record CffFontDict(CffDict Entries, CffDict Private, CffIndex LocalSubrs);
