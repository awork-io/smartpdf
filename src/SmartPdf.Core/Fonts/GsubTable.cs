namespace SmartPdf.Core.Fonts;

/// <summary>Parses <c>GSUB</c>: single (1), ligature (4), chaining context (6) and extension (7) lookups.</summary>
internal static class GsubTable
{
    internal static LayoutTable Parse(LayoutReader reader) => LayoutTable.Parse(reader, extensionType: 7, ParseSubtable);

    private static LayoutSubtable? ParseSubtable(LayoutReader reader, int type, int offset) => type switch
    {
        1 => SingleSubstitution.Parse(reader, offset),
        4 => LigatureSubstitution.Parse(reader, offset),
        6 => ChainContext.Parse(reader, offset),
        _ => null,
    };
}
