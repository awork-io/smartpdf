using System.Text;
using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Text;

/// <summary>
/// Shapes left-to-right text with the font's OpenType tables: ligatures and other substitutions from
/// <c>GSUB</c>, kerning from <c>GPOS</c> or the legacy <c>kern</c> table.
/// </summary>
/// <remarks>
/// <see cref="ShapingOptions.Features"/> turns features on (<c>smcp</c>, <c>+smcp</c>) or off
/// (<c>-liga</c>, <c>kern=0</c>). <see cref="ShapingOptions.Direction"/> is ignored.
/// </remarks>
public sealed class OpenTypeTextShaper : ITextShaper
{
    private static readonly string[] DefaultFeatures = ["rvrn", "ccmp", "locl", "rlig", "rclt", "calt", "clig", "liga", "kern", "dist"];

    /// <inheritdoc/>
    public GlyphRun Shape(string text, TrueTypeFont font, ShapingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(font);

        var glyphs = MapCharacters(text, font);
        var engine = new LookupEngine(font, glyphs);
        var tables = font.LayoutTables;
        var script = OpenTypeScript.TagFor(options?.Script, text);
        var features = EnabledFeatures(options);

        if (tables.Gsub is { } gsub)
        {
            foreach (var lookup in Lookups(gsub, gsub.SelectLanguageSystem(script), features))
            {
                engine.Substitute(lookup);
            }
        }

        foreach (var glyph in glyphs)
        {
            glyph.AdvanceX = font.GetAdvanceWidth(glyph.GlyphId);
        }

        var hasPositioningKern = false;
        if (tables.Gpos is { } gpos)
        {
            var system = gpos.SelectLanguageSystem(script);
            hasPositioningKern = system is not null
                && system.Features.Any(index => index < gpos.Features.Length && gpos.Features[index].Tag == "kern");
            foreach (var lookup in Lookups(gpos, system, features))
            {
                engine.Position(lookup);
            }
        }

        if (!hasPositioningKern && features.Contains("kern") && tables.Kern is { } kerning)
        {
            engine.Kern(kerning);
        }

        foreach (var glyph in glyphs.Where(engine.IsMark))
        {
            glyph.AdvanceX = 0;
        }

        return new GlyphRun(text, font, glyphs.Select(static g => new ShapedGlyph(g.GlyphId, g.AdvanceX, g.OffsetX, g.OffsetY, g.Cluster)));
    }

    // One glyph per scalar; all characters of a grapheme cluster share its cluster index.
    private static List<ShapingGlyph> MapCharacters(string text, TrueTypeFont font)
    {
        var glyphs = new List<ShapingGlyph>(text.Length);
        var boundaries = GraphemeSegmenter.Boundaries(text);
        var cluster = 0;
        var boundary = 0;
        for (var index = 0; index < text.Length;)
        {
            if (index >= boundaries[boundary])
            {
                cluster = boundaries[boundary++];
            }

            // An unpaired surrogate decodes as U+FFFD and consumes one code unit.
            Rune.DecodeFromUtf16(text.AsSpan(index), out var rune, out var length);
            var isCombining = GraphemeProperties.Of(rune.Value).Class == GraphemeBreakClass.Extend;
            glyphs.Add(new ShapingGlyph(font.GetGlyphId(rune.Value), cluster, isCombining));
            index += length;
        }

        return glyphs;
    }

    private static HashSet<string> EnabledFeatures(ShapingOptions? options)
    {
        var features = new HashSet<string>(DefaultFeatures, StringComparer.Ordinal);
        foreach (var setting in options?.Features ?? [])
        {
            if (setting.StartsWith('-'))
            {
                features.Remove(setting[1..]);
            }
            else if (setting.EndsWith("=0", StringComparison.Ordinal))
            {
                features.Remove(setting[..^2]);
            }
            else
            {
                var tag = setting.StartsWith('+') ? setting[1..] : setting;
                features.Add(tag.EndsWith("=1", StringComparison.Ordinal) ? tag[..^2] : tag);
            }
        }

        return features;
    }

    // Lookups run in the order of the lookup list, each once, whichever feature asked for them.
    private static IEnumerable<LayoutLookup> Lookups(LayoutTable table, LayoutLanguageSystem? system, HashSet<string> enabled)
    {
        var indices = new SortedSet<int>();
        if (system is not null)
        {
            foreach (var index in system.Features.Where(i => i < table.Features.Length && enabled.Contains(table.Features[i].Tag)))
            {
                indices.UnionWith(table.Features[index].Lookups.Select(static i => (int)i));
            }

            if (system.RequiredFeature < table.Features.Length)
            {
                indices.UnionWith(table.Features[system.RequiredFeature].Lookups.Select(static i => (int)i));
            }
        }

        return indices.Where(i => i < table.Lookups.Length).Select(i => table.Lookups[i]);
    }
}
