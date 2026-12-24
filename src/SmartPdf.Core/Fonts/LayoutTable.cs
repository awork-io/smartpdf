namespace SmartPdf.Core.Fonts;

/// <summary>The script, feature and lookup lists that <c>GSUB</c> and <c>GPOS</c> share.</summary>
internal sealed class LayoutTable
{
    private readonly Dictionary<string, LayoutLanguageSystem?> _scripts;

    private LayoutTable(Dictionary<string, LayoutLanguageSystem?> scripts, LayoutFeature[] features, LayoutLookup[] lookups)
    {
        _scripts = scripts;
        Features = features;
        Lookups = lookups;
    }

    internal LayoutFeature[] Features { get; }

    internal LayoutLookup[] Lookups { get; }

    /// <summary>Parses the common lists.</summary>
    /// <param name="reader">The table.</param>
    /// <param name="extensionType">The lookup type that only points at another subtable.</param>
    /// <param name="parseSubtable">Parses a subtable of a lookup type; returns <c>null</c> for unsupported types.</param>
    internal static LayoutTable Parse(LayoutReader reader, int extensionType, Func<LayoutReader, int, int, LayoutSubtable?> parseSubtable)
    {
        if (reader.UInt16(0) != 1)
        {
            throw new InvalidDataException("Unknown layout table version.");
        }

        return new LayoutTable(
            ParseScripts(reader, reader.UInt16(4)),
            ParseFeatures(reader, reader.UInt16(6)),
            ParseLookups(reader, reader.UInt16(8), extensionType, parseSubtable));
    }

    /// <summary>
    /// Gets the language system for a script tag. Like HarfBuzz, it falls back to <c>DFLT</c>, <c>dflt</c>
    /// and <c>latn</c> when the font does not list the script.
    /// </summary>
    internal LayoutLanguageSystem? SelectLanguageSystem(string script)
    {
        foreach (var tag in (ReadOnlySpan<string>)[script, "DFLT", "dflt", "latn"])
        {
            if (_scripts.TryGetValue(tag, out var system))
            {
                return system;
            }
        }

        return null;
    }

    private static Dictionary<string, LayoutLanguageSystem?> ParseScripts(LayoutReader reader, int list)
    {
        var scripts = new Dictionary<string, LayoutLanguageSystem?>(StringComparer.Ordinal);
        var count = reader.UInt16(list);
        for (var i = 0; i < count; i++)
        {
            var record = list + 2 + (6 * i);
            var script = list + reader.UInt16(record + 4);
            var offset = reader.UInt16(script);
            LayoutLanguageSystem? system = null;
            if (offset != 0)
            {
                var languageSystem = script + offset;
                system = new LayoutLanguageSystem(reader.UInt16(languageSystem + 2), reader.CountedArray(languageSystem + 4));
            }

            scripts.TryAdd(reader.Tag(record), system);
        }

        return scripts;
    }

    private static LayoutFeature[] ParseFeatures(LayoutReader reader, int list)
    {
        var count = reader.UInt16(list);
        reader.Charge(count);
        var features = new LayoutFeature[count];
        for (var i = 0; i < count; i++)
        {
            var record = list + 2 + (6 * i);
            var feature = list + reader.UInt16(record + 4);
            features[i] = new LayoutFeature(reader.Tag(record), reader.CountedArray(feature + 2));
        }

        return features;
    }

    private static LayoutLookup[] ParseLookups(
        LayoutReader reader, int list, int extensionType, Func<LayoutReader, int, int, LayoutSubtable?> parseSubtable)
    {
        var offsets = reader.CountedArray(list);
        var lookups = new LayoutLookup[offsets.Length];
        for (var i = 0; i < offsets.Length; i++)
        {
            var lookup = list + offsets[i];
            var type = reader.UInt16(lookup);
            var flags = reader.UInt16(lookup + 2);
            var subtableOffsets = reader.CountedArray(lookup + 4);
            var markFilteringSet = (flags & 0x10) != 0 ? reader.UInt16(lookup + 6 + (2 * subtableOffsets.Length)) : 0;

            var subtables = new List<LayoutSubtable>(subtableOffsets.Length);
            foreach (var subtableOffset in subtableOffsets)
            {
                var offset = lookup + subtableOffset;
                var subtableType = (int)type;
                if (type == extensionType && reader.UInt16(offset) == 1)
                {
                    // An extension holds the real lookup type and a 32-bit offset to the subtable.
                    subtableType = reader.UInt16(offset + 2);
                    offset = (int)Math.Min(offset + (long)reader.UInt32(offset + 4), int.MaxValue);
                }

                if (subtableType != extensionType && parseSubtable(reader, subtableType, offset) is { } subtable)
                {
                    subtables.Add(subtable);
                }
            }

            lookups[i] = new LayoutLookup(flags, markFilteringSet, [.. subtables]);
        }

        return lookups;
    }
}
