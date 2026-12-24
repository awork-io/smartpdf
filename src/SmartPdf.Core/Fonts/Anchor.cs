namespace SmartPdf.Core.Fonts;

/// <summary>An attachment point of a glyph in font units. Contour points and device tables are not used.</summary>
/// <param name="X">Horizontal coordinate.</param>
/// <param name="Y">Vertical coordinate.</param>
internal readonly record struct Anchor(short X, short Y)
{
    /// <summary>Reads an anchor table of format 1, 2 or 3; all start with the coordinates.</summary>
    internal static Anchor Parse(LayoutReader reader, int offset) =>
        reader.UInt16(offset) is >= 1 and <= 3
            ? new Anchor(reader.Int16(offset + 2), reader.Int16(offset + 4))
            : throw new InvalidDataException("Unknown anchor format.");
}
