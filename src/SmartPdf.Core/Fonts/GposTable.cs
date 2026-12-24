namespace SmartPdf.Core.Fonts;

/// <summary>Parses <c>GPOS</c>: single (1), pair (2), mark attachment (4 to 6), chaining context (8) and extension (9) lookups.</summary>
internal static class GposTable
{
    internal static LayoutTable Parse(LayoutReader reader) => LayoutTable.Parse(reader, extensionType: 9, ParseSubtable);

    private static LayoutSubtable? ParseSubtable(LayoutReader reader, int type, int offset) => type switch
    {
        1 when reader.UInt16(offset) is 1 or 2 => SinglePositioning.Parse(reader, offset),
        2 when reader.UInt16(offset) == 1 => GlyphPairPositioning.Parse(reader, offset),
        2 when reader.UInt16(offset) == 2 => ClassPairPositioning.Parse(reader, offset),
        4 or 5 or 6 => MarkAttachmentPositioning.Parse(reader, offset, (MarkAttachmentKind)type),
        8 => ChainContext.Parse(reader, offset),
        _ => null,
    };
}
