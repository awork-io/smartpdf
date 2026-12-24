namespace SmartPdf.Core.Text;

/// <summary>Extended grapheme clusters, the user-perceived characters of UAX #29.</summary>
internal static class GraphemeSegmenter
{
    /// <summary>Gets the UTF-16 index after each cluster, in order. Empty text has none.</summary>
    internal static List<int> Boundaries(string text)
    {
        var boundaries = new List<int>();
        var previous = default(GraphemeBreakClass);
        var afterLinker = false;
        var emoji = 0; // 1 after a pictograph and its extenders, 2 after a ZWJ that follows those.
        var regionalIndicators = 0;

        for (var index = 0; index < text.Length;)
        {
            var current = GraphemeProperties.Of(CodePoint.At(text, index, out var length));

            var isBoundary = (previous, current.Class) switch
            {
                (GraphemeBreakClass.CR, GraphemeBreakClass.LF) => false, // GB3
                (GraphemeBreakClass.Control or GraphemeBreakClass.CR or GraphemeBreakClass.LF, _) => true, // GB4
                (_, GraphemeBreakClass.Control or GraphemeBreakClass.CR or GraphemeBreakClass.LF) => true, // GB5
                (GraphemeBreakClass.L, GraphemeBreakClass.L or GraphemeBreakClass.V or GraphemeBreakClass.LV or GraphemeBreakClass.LVT) => false, // GB6
                (GraphemeBreakClass.LV or GraphemeBreakClass.V, GraphemeBreakClass.V or GraphemeBreakClass.T) => false, // GB7
                (GraphemeBreakClass.LVT or GraphemeBreakClass.T, GraphemeBreakClass.T) => false, // GB8
                (_, GraphemeBreakClass.Extend or GraphemeBreakClass.ZWJ or GraphemeBreakClass.SpacingMark) => false, // GB9, GB9a
                (GraphemeBreakClass.Prepend, _) => false, // GB9b
                _ when afterLinker && current.IndicConjunct == IndicConjunctBreak.Consonant => false, // GB9c
                _ when emoji == 2 && current.IsPictographic => false, // GB11
                (GraphemeBreakClass.RegionalIndicator, GraphemeBreakClass.RegionalIndicator) => regionalIndicators % 2 == 0, // GB12, GB13
                _ => true,
            };

            if (isBoundary && index > 0)
            {
                boundaries.Add(index);
            }

            afterLinker = current.IndicConjunct == IndicConjunctBreak.Linker
                || (afterLinker && current.IndicConjunct == IndicConjunctBreak.Extend);
            emoji = current switch
            {
                { IsPictographic: true } => 1,
                { Class: GraphemeBreakClass.Extend } when emoji == 1 => 1,
                { Class: GraphemeBreakClass.ZWJ } when emoji == 1 => 2,
                _ => 0,
            };
            regionalIndicators = current.Class == GraphemeBreakClass.RegionalIndicator ? regionalIndicators + 1 : 0;
            previous = current.Class;
            index += length;
        }

        if (text.Length > 0)
        {
            boundaries.Add(text.Length);
        }

        return boundaries;
    }
}
