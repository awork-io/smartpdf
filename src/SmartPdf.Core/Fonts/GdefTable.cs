namespace SmartPdf.Core.Fonts;

/// <summary>The parts of <c>GDEF</c> that decide which glyphs a lookup skips.</summary>
/// <param name="GlyphClasses">Glyph classes (1 base, 2 ligature, 3 mark, 4 component), or <c>null</c>.</param>
/// <param name="MarkAttachClasses">Mark attachment classes.</param>
/// <param name="MarkGlyphSets">Mark filtering sets.</param>
internal sealed record GdefTable(ClassDefTable? GlyphClasses, ClassDefTable MarkAttachClasses, CoverageTable[] MarkGlyphSets)
{
    internal static GdefTable Parse(LayoutReader reader)
    {
        if (reader.UInt16(0) != 1)
        {
            throw new InvalidDataException("Unknown GDEF version.");
        }

        var glyphClasses = reader.UInt16(4);
        var markAttachClasses = reader.UInt16(10);
        var markGlyphSets = reader.UInt16(2) >= 2 ? reader.UInt16(12) : 0;

        CoverageTable[] sets = [];
        if (markGlyphSets != 0)
        {
            var count = reader.UInt16(markGlyphSets + 2);
            reader.Charge(count);
            sets = new CoverageTable[count];
            for (var i = 0; i < count; i++)
            {
                var offset = markGlyphSets + (long)reader.UInt32(markGlyphSets + 4 + (4 * i));
                sets[i] = CoverageTable.Parse(reader, checked((int)Math.Min(offset, int.MaxValue)));
            }
        }

        return new GdefTable(
            glyphClasses == 0 ? null : ClassDefTable.Parse(reader, glyphClasses),
            markAttachClasses == 0 ? ClassDefTable.Empty : ClassDefTable.Parse(reader, markAttachClasses),
            sets);
    }
}
