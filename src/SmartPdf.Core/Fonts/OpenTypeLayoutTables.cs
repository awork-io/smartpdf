namespace SmartPdf.Core.Fonts;

/// <summary>
/// The optional layout tables of a font. A table that is missing or broken is <c>null</c>,
/// so shaping continues without it.
/// </summary>
/// <param name="Gdef">Glyph definitions.</param>
/// <param name="Gsub">Glyph substitutions.</param>
/// <param name="Gpos">Glyph positioning.</param>
/// <param name="Kern">Legacy kerning.</param>
internal sealed record OpenTypeLayoutTables(GdefTable? Gdef, LayoutTable? Gsub, LayoutTable? Gpos, KerningTable? Kern)
{
    internal static OpenTypeLayoutTables Parse(SfntDirectory directory) => new(
        ParseOrSkip(directory, "GDEF", GdefTable.Parse),
        ParseOrSkip(directory, "GSUB", GsubTable.Parse),
        ParseOrSkip(directory, "GPOS", GposTable.Parse),
        ParseOrSkip(directory, "kern", KerningTable.Parse));

    private static T? ParseOrSkip<T>(SfntDirectory directory, string tag, Func<LayoutReader, T> parse)
        where T : class
    {
        if (!directory.TryGet(tag, out var table))
        {
            return null;
        }

        try
        {
            return parse(new LayoutReader(table));
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
