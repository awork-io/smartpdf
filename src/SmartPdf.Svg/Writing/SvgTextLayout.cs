using System.Globalization;
using System.Text;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Model;
using SmartPdf.Core.Text;
using SmartPdf.Svg.Parsing;

namespace SmartPdf.Svg.Writing;

/// <summary>
/// Shapes and places the text of a graphic with the fonts of one host, and reports what cannot be painted.
/// </summary>
internal sealed class SvgTextLayout
{
    private const int MaximumListed = 8;

    private readonly Dictionary<SvgTextCommand, List<SvgPlacedRun>> _commands = new(ReferenceEqualityComparer.Instance);
    private readonly SvgDiagnosticCollector _diagnostics = new();
    private readonly SvgWriteOptions _options;

    private SvgTextLayout(SvgWriteOptions options) => _options = options;

    /// <summary>Gets what was found while placing the text.</summary>
    internal NodeList<Diagnostic> Diagnostics => _diagnostics.ToList();

    /// <summary>Gets all glyph runs that are painted, in no particular order.</summary>
    internal IReadOnlyList<GlyphRun> Runs => [.. _commands.Values.SelectMany(static runs => runs).Select(static run => run.Run)];

    internal static SvgTextLayout Create(NodeList<SvgCommand> commands, SvgWriteOptions options)
    {
        var layout = new SvgTextLayout(options);
        layout.Visit(commands);
        return layout;
    }

    internal IReadOnlyList<SvgPlacedRun> RunsOf(SvgTextCommand command) => _commands[command];

    private void Visit(NodeList<SvgCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is SvgGroupCommand group)
            {
                Visit(group.Commands);
            }
            else if (command is SvgTextCommand text && !_commands.ContainsKey(text))
            {
                _commands.Add(text, Place(text));
            }
        }
    }

    // A chunk starts at each absolute position; text-anchor moves it as a whole (SVG 1.1 §10.9).
    private List<SvgPlacedRun> Place(SvgTextCommand text)
    {
        List<SvgPlacedRun> placed = [];
        List<(SvgTextSpan Span, GlyphRun? Run, double X, double Y)> chunk = [];
        var (x, y, start) = (0.0, 0.0, 0.0);
        foreach (var span in text.Spans)
        {
            if ((span.X is not null || span.Y is not null) && chunk.Count > 0)
            {
                x = Finish(chunk, start, x, placed);
            }

            if (chunk.Count == 0)
            {
                x = (span.X ?? x) + span.Dx;
                y = (span.Y ?? y) + span.Dy;
                start = x;
            }
            else
            {
                x += span.Dx;
                y += span.Dy;
            }

            var run = Shape(span, text.Source);
            chunk.Add((span, run, x, y));
            if (run is not null)
            {
                x += run.Glyphs.Sum(static glyph => (long)glyph.AdvanceX) * span.FontSize / run.Font.UnitsPerEm;
            }
        }

        Finish(chunk, start, x, placed);
        return placed;
    }

    // Returns where the text goes on.
    private static double Finish(
        List<(SvgTextSpan Span, GlyphRun? Run, double X, double Y)> chunk, double start, double end, List<SvgPlacedRun> placed)
    {
        if (chunk.Count == 0)
        {
            return end;
        }

        var shift = chunk[0].Span.Anchor switch
        {
            SvgTextAnchor.Middle => (start - end) / 2,
            SvgTextAnchor.End => start - end,
            _ => 0,
        };
        foreach (var (span, run, x, y) in chunk)
        {
            // PDF has limits on numbers; a position this far out is not on any page.
            if (run is { Glyphs.Count: > 0 } && span.Fill is { } fill
                && Math.Abs(x + shift) <= SvgNumberScanner.Limit && Math.Abs(y) <= SvgNumberScanner.Limit)
            {
                placed.Add(new SvgPlacedRun(run, x + shift, y, span.FontSize, fill));
            }
        }

        chunk.Clear();
        return end + shift;
    }

    private GlyphRun? Shape(SvgTextSpan span, string path)
    {
        var font = span switch
        {
            { Bold: true } => _options.BoldFont,
            { Italic: true } => _options.ItalicFont,
            _ => null,
        } ?? _options.Font;
        if (font is null)
        {
            _diagnostics.Warning(
                SvgDiagnosticCollector.NoTextFont,
                path,
                "<text> was not painted because there is no font.",
                "Set RenderOptions.DefaultFont, or SvgWriteOptions.Font for SvgPdfWriter.");
            return null;
        }

        if (!font.CanEmbedSubset)
        {
            _diagnostics.Warning(
                SvgDiagnosticCollector.NoTextFont,
                path,
                $"<text> was not painted because the licence of font '{font.PostScriptName}' does not allow embedding a subset.",
                "Use a font whose licence allows embedding a subset.");
            return null;
        }

        var text = Covered(span.Text, font, path);
        if (text.Length == 0)
        {
            return null;
        }

        var run = _options.TextShaper.Shape(text, font);

        // A shaper that keeps an invisible character the font lacks, such as a variation selector, shows .notdef.
        if (run.Glyphs.Any(static glyph => glyph.GlyphId == 0))
        {
            text = string.Concat(text.EnumerateRunes().Where(rune => font.GetGlyphId(rune.Value) != 0));
            run = _options.TextShaper.Shape(text, font);
        }

        return run;
    }

    // PDF/A and PDF/UA forbid the glyph for missing characters, and nothing else would tell that it is painted.
    private string Covered(string text, TrueTypeFont font, string path)
    {
        var kept = new StringBuilder(text.Length);
        List<string> missing = [];
        foreach (var rune in text.EnumerateRunes())
        {
            // Byte order marks and noncharacters must not reach /ToUnicode (ISO 14289-1 §7.21.7).
            if (rune.Value is 0xFEFF or 0xFFFE)
            {
                continue;
            }

            if (font.GetGlyphId(rune.Value) != 0 || IsInvisible(rune))
            {
                kept.Append(rune.ToString());
            }
            else if (missing.Count < MaximumListed)
            {
                var name = string.Create(CultureInfo.InvariantCulture, $"U+{rune.Value:X4}");
                if (!missing.Contains(name))
                {
                    missing.Add(name);
                }
            }
        }

        if (missing.Count > 0)
        {
            _diagnostics.Warning(
                SvgDiagnosticCollector.MissingGlyph,
                path,
                $"The font has no glyph for {string.Join(", ", missing)}; these characters were left out.",
                "Use a font that covers these characters.");
        }

        return kept.ToString();
    }

    // Joiners, direction marks and variation selectors steer shaping and need no glyph of their own.
    private static bool IsInvisible(Rune rune) =>
        Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format || rune.Value is (>= 0xFE00 and <= 0xFE0F) or (>= 0xE0100 and <= 0xE01EF);
}
