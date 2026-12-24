using System.Runtime.InteropServices;
using System.Text;
using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Text;

/// <summary>
/// Shapes text with the font's OpenType tables: ligatures, cursive forms and other substitutions from
/// <c>GSUB</c>, kerning and mark attachment from <c>GPOS</c>, or kerning from the legacy <c>kern</c> table.
/// Glyphs come in visual order, from left to right.
/// </summary>
/// <remarks>
/// <see cref="ShapingOptions.Features"/> turns features on (<c>smcp</c>, <c>+smcp</c>) or off
/// (<c>-liga</c>, <c>kern=0</c>). Without <see cref="ShapingOptions.Direction"/>, the Unicode Bidirectional
/// Algorithm splits the text into left-to-right and right-to-left runs. With it, the text is one run.
/// </remarks>
public sealed class OpenTypeTextShaper : ITextShaper
{
    private static readonly string[] DefaultFeatures =
        ["rvrn", "ccmp", "locl", "rlig", "rclt", "calt", "clig", "liga", "kern", "dist", "mark", "mkmk", "abvm", "blwm"];

    // The positional features and the joining form each of them applies to.
    private static readonly (string Tag, JoiningForm Form)[] FormFeatures =
        [("isol", JoiningForm.Isolated), ("fina", JoiningForm.Final), ("medi", JoiningForm.Medial), ("init", JoiningForm.Initial)];

    // Cursive scripts apply their features in this order; all other features come after the last stage.
    private static readonly string[][] JoiningStages =
        [["rvrn"], ["rtla", "ccmp", "locl"], ["isol"], ["fina"], ["medi"], ["init"], ["rlig"], ["rclt", "calt"]];

    /// <inheritdoc/>
    public GlyphRun Shape(string text, TrueTypeFont font, ShapingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(font);

        var glyphs = new List<ShapedGlyph>(text.Length);
        if (options?.Direction is null && BidiAlgorithm.MayBeRightToLeft(text))
        {
            foreach (var run in BidiAlgorithm.Analyze(text).GetVisualRuns())
            {
                ShapeRun(text.Substring(run.Start, run.Length), run.Start, run.Direction, font, options, glyphs);
            }
        }
        else
        {
            ShapeRun(text, 0, options?.Direction ?? TextDirection.LeftToRight, font, options, glyphs);
        }

        return new GlyphRun(text, font, glyphs);
    }

    // Shapes text of one direction and appends its glyphs in visual order.
    private static void ShapeRun(
        string text, int start, TextDirection direction, TrueTypeFont font, ShapingOptions? options, List<ShapedGlyph> output)
    {
        var rightToLeft = direction == TextDirection.RightToLeft;
        var script = OpenTypeScript.TagFor(options?.Script, text);
        var joining = script is "arab" or "syrc";
        var features = EnabledFeatures(options, rightToLeft, joining);
        var glyphs = MapCharacters(text, font, rightToLeft, joining);
        var engine = new LookupEngine(font, glyphs);
        var tables = font.LayoutTables;

        if (tables.Gsub is { } gsub)
        {
            Substitute(engine, gsub, gsub.SelectLanguageSystem(script), features, joining);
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
            foreach (var lookup in Lookups(gpos, system, features, withRequired: true))
            {
                engine.Position(gpos, lookup);
            }
        }

        if (!hasPositioningKern && features.Contains("kern") && tables.Kern is { } kerning)
        {
            // Kerning tables list pairs in visual order.
            if (rightToLeft)
            {
                glyphs.Reverse();
                engine.Kern(kerning);
                glyphs.Reverse();
            }
            else
            {
                engine.Kern(kerning);
            }
        }

        foreach (var glyph in glyphs.Where(engine.IsMark))
        {
            glyph.AdvanceX = 0;
        }

        engine.FinishAttachments(rightToLeft);
        HideInvisible(glyphs, font);
        if (rightToLeft)
        {
            glyphs.Reverse();
        }

        output.AddRange(glyphs.Select(g => new ShapedGlyph(g.GlyphId, g.AdvanceX, g.OffsetX, g.OffsetY, start + g.Cluster)));
    }

    // One glyph per scalar in logical order; all characters of a grapheme cluster share its cluster index.
    private static List<ShapingGlyph> MapCharacters(string text, TrueTypeFont font, bool rightToLeft, bool joining)
    {
        var codePoints = new List<int>(text.Length);
        var clusters = new List<int>(text.Length);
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

            // The zero width non-joiner separates letters, so it keeps its own cluster, as in HarfBuzz.
            if (rune.Value == 0x200C)
            {
                cluster = index;
            }

            codePoints.Add(rune.Value);
            clusters.Add(cluster);
            index += length;
        }

        var span = CollectionsMarshal.AsSpan(codePoints);
        CombiningMarkOrder.Apply(span);
        if (joining)
        {
            ArabicComposition.Apply(codePoints, clusters, font);
        }

        var forms = joining ? ArabicJoining.Forms(CollectionsMarshal.AsSpan(codePoints)) : null;

        var glyphs = new List<ShapingGlyph>(codePoints.Count);
        for (var i = 0; i < codePoints.Count; i++)
        {
            var codePoint = codePoints[i];

            // Brackets and similar characters are mirrored in right-to-left text, if the font has the mirror image.
            var shown = rightToLeft && BidiAlgorithm.Mirror(codePoint) is var mirrored && mirrored != codePoint
                && font.GetGlyphId(mirrored) != 0 ? mirrored : codePoint;
            var isCombining = GraphemeProperties.Of(codePoint).Class == GraphemeBreakClass.Extend;
            glyphs.Add(new ShapingGlyph(font.GetGlyphId(shown), clusters[i], isCombining)
            {
                Form = forms?[i] ?? JoiningForm.None,
                IsInvisible = codePoint is 0x61C or (>= 0x200C and <= 0x200F) or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069),
            });
        }

        return glyphs;
    }

    // Like HarfBuzz, shows a space without width for them, or nothing when the font has no space.
    private static void HideInvisible(List<ShapingGlyph> glyphs, TrueTypeFont font)
    {
        var space = font.GetGlyphId(' ');
        if (space == 0)
        {
            glyphs.RemoveAll(static g => g.IsInvisible);
            return;
        }

        foreach (var glyph in glyphs.Where(static g => g.IsInvisible))
        {
            glyph.GlyphId = space;
            (glyph.AdvanceX, glyph.OffsetX, glyph.OffsetY) = (0, 0, 0);
        }
    }

    private static HashSet<string> EnabledFeatures(ShapingOptions? options, bool rightToLeft, bool joining)
    {
        var features = new HashSet<string>(DefaultFeatures, StringComparer.Ordinal);
        if (rightToLeft)
        {
            features.Add("rtla");
        }

        if (joining)
        {
            features.UnionWith(FormFeatures.Select(static f => f.Tag));
        }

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

    // Cursive scripts apply their features in stages, so that for example ligatures see the positional forms.
    private static void Substitute(
        LookupEngine engine, LayoutTable gsub, LayoutLanguageSystem? system, HashSet<string> features, bool joining)
    {
        var remaining = new HashSet<string>(features, StringComparer.Ordinal);
        if (joining)
        {
            foreach (var stage in JoiningStages)
            {
                var form = FormFeatures.FirstOrDefault(f => f.Tag == stage[0]).Form;
                var enabled = stage.Where(remaining.Remove).ToHashSet(StringComparer.Ordinal);
                foreach (var lookup in Lookups(gsub, system, enabled, withRequired: false))
                {
                    engine.Substitute(gsub, lookup, form);
                }
            }
        }

        foreach (var lookup in Lookups(gsub, system, remaining, withRequired: true))
        {
            engine.Substitute(gsub, lookup, JoiningForm.None);
        }
    }

    // Lookups run in the order of the lookup list, each once, whichever feature asked for them.
    private static IEnumerable<LayoutLookup> Lookups(
        LayoutTable table, LayoutLanguageSystem? system, HashSet<string> enabled, bool withRequired)
    {
        var indices = new SortedSet<int>();
        if (system is not null)
        {
            foreach (var index in system.Features.Where(i => i < table.Features.Length && enabled.Contains(table.Features[i].Tag)))
            {
                indices.UnionWith(table.Features[index].Lookups.Select(static i => (int)i));
            }

            if (withRequired && system.RequiredFeature < table.Features.Length)
            {
                indices.UnionWith(table.Features[system.RequiredFeature].Lookups.Select(static i => (int)i));
            }
        }

        return indices.Where(i => i < table.Lookups.Length).Select(i => table.Lookups[i]);
    }
}
