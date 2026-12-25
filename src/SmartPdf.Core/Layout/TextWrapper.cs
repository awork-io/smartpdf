using SmartPdf.Core.Text;

namespace SmartPdf.Core.Layout;

/// <summary>
/// Breaks the text of several styled spans into lines that fit a width (UAX #14), splitting a word between
/// grapheme clusters only if it is wider than a line. Text beyond a line limit is replaced by an ellipsis.
/// </summary>
internal sealed class TextWrapper
{
    private const char SoftHyphen = '\u00AD';
    private const char ZeroWidthSpace = '\u200B';
    private const string LineTerminators = "\r\n\v\f\u0085\u2028\u2029";

    private readonly IReadOnlyList<InlineSpan> _spans;
    private readonly ITextShaper _shaper;
    private readonly int[] _starts;
    private readonly string _text;
    private readonly CancellationToken _cancellation;

    internal TextWrapper(IReadOnlyList<InlineSpan> spans, ITextShaper shaper, CancellationToken cancellation = default)
    {
        _spans = spans;
        _shaper = shaper;
        _cancellation = cancellation;
        _starts = new int[spans.Count];
        for (var i = 1; i < spans.Count; i++)
        {
            _starts[i] = _starts[i - 1] + spans[i - 1].Text.Length;
        }

        _text = string.Concat(spans.Select(static s => s.Text));
    }

    /// <summary>Wraps the text. Spans of the lines are relative to the top-left corner of each line.</summary>
    /// <param name="width">The available width in points.</param>
    /// <param name="style">The style of the block, for alignment.</param>
    /// <param name="overflow">Whether a single cluster is wider than a line.</param>
    /// <param name="maxLines">The most lines to return; the last one ends with an ellipsis if text is left over.</param>
    /// <returns>The lines from top to bottom.</returns>
    internal List<LineFragment> Wrap(double width, ResolvedStyle style, out bool overflow, int? maxLines = null)
    {
        overflow = false;
        var lines = new List<LineFragment>();
        var opportunities = LineBreaker.Opportunities(_text);
        var clusters = GraphemeSegmenter.Boundaries(_text);
        var next = 0;
        var from = 0;
        while (from < _text.Length)
        {
            _cancellation.ThrowIfCancellationRequested();
            var tooWide = false;
            while (opportunities[next].Index <= from)
            {
                next++;
            }

            var (end, mandatory) = FitWords(opportunities, next, from, width);
            if (end == 0)
            {
                // Not even the first word fits: split it.
                var limit = opportunities[next].Index;
                foreach (var boundary in clusters.Append(limit).Where(b => b > from && b <= limit).Order())
                {
                    if (Measure(from, VisibleEnd(from, boundary), lineEnd: false) <= width + MeasuredBlock.Tolerance)
                    {
                        end = boundary;
                    }
                    else
                    {
                        break;
                    }
                }

                if (end == 0)
                {
                    end = clusters.Append(limit).Where(b => b > from).Min();
                    tooWide = true;
                }

                // Nothing but white space is left of the word: it belongs to this line.
                if (VisibleEnd(from, limit) <= end)
                {
                    end = limit;
                }

                mandatory = end == limit && opportunities[next].IsMandatory;
            }

            var following = end;
            while (!mandatory && following < _text.Length && IsHangingSpace(_text[following]))
            {
                following++;
            }

            if (lines.Count + 1 == maxLines && following < _text.Length)
            {
                lines.Add(Truncated(from, end, clusters, width, style, out tooWide));
                overflow |= tooWide;
                break;
            }

            overflow |= tooWide;
            lines.Add(Line(from, end, mandatory, width, style));
            from = following;
        }

        return lines;
    }

    /// <summary>The width of the longest unbreakable piece and of the longest line without wrapping.</summary>
    internal (double Minimum, double Maximum) Widths()
    {
        var (minimum, maximum) = (0.0, 0.0);
        var (from, lineStart, pieces) = (0, 0, 0.0);
        foreach (var opportunity in LineBreaker.Opportunities(_text))
        {
            _cancellation.ThrowIfCancellationRequested();
            var visible = VisibleEnd(from, opportunity.Index);
            var piece = Measure(from, visible, !opportunity.IsMandatory);
            minimum = Math.Max(minimum, piece);

            // Wrapping adds up the pieces before it measures a line, so both must fit the width.
            maximum = Math.Max(maximum, pieces + piece);
            if (opportunity.IsMandatory)
            {
                maximum = Math.Max(maximum, Measure(lineStart, VisibleEnd(lineStart, opportunity.Index), lineEnd: false));
                (lineStart, pieces) = (opportunity.Index, 0);
            }
            else
            {
                pieces += Measure(from, opportunity.Index, lineEnd: false);
            }

            from = opportunity.Index;
        }

        return (minimum, maximum);
    }

    // The last allowed line: as many of its clusters as fit with an ellipsis behind them.
    private LineFragment Truncated(int from, int end, List<int> clusters, double width, ResolvedStyle style, out bool tooWide)
    {
        foreach (var cut in clusters.Where(b => b > from && b < end).Append(end).Prepend(from).OrderDescending())
        {
            var kept = cut;
            while (kept > from && (char.IsWhiteSpace(_text[kept - 1]) || _text[kept - 1] is SoftHyphen or ZeroWidthSpace))
            {
                kept--;
            }

            var line = Ellipsized(from, kept);
            tooWide = line.Measure(0, line._text.Length, lineEnd: false) > width + MeasuredBlock.Tolerance;
            if (!tooWide || kept == from)
            {
                return line.Line(0, line._text.Length, mandatory: true, width, style);
            }
        }

        throw new InvalidOperationException("A line always has a cut at its start.");
    }

    // The text of a range with an ellipsis in the style of its last span.
    private TextWrapper Ellipsized(int from, int to)
    {
        var spans = new List<InlineSpan>();
        for (var i = 0; i < _spans.Count; i++)
        {
            var start = Math.Max(from, _starts[i]);
            var end = Math.Min(to, _starts[i] + _spans[i].Text.Length);
            if (start < end)
            {
                spans.Add(_spans[i] with { Text = _text[start..end] });
            }
        }

        if (spans.Count == 0)
        {
            spans.Add(SpanAt(from) with { Text = string.Empty });
        }

        var last = spans[^1];
        spans[^1] = last with { Text = last.Text + (last.Font.GetGlyphId('\u2026') == 0 ? "..." : "\u2026") };
        return new TextWrapper(spans, _shaper, _cancellation);
    }

    private InlineSpan SpanAt(int index) => _spans[Math.Max(0, Array.FindLastIndex(_starts, s => s <= index))];

    private static bool IsHangingSpace(char c) =>
        c is ' ' or '\u1680' or (>= '\u2000' and <= '\u2006') or (>= '\u2008' and <= '\u200A') or '\u205F' or '\u3000';

    // The furthest break opportunity that fits; (0, false) if the first one does not.
    private (int End, bool Mandatory) FitWords(List<LineBreakOpportunity> opportunities, int first, int from, double width)
    {
        var limit = width + MeasuredBlock.Tolerance;
        var best = first - 1;
        var estimate = 0.0;
        var previous = from;
        for (var i = first; i < opportunities.Count; i++)
        {
            var opportunity = opportunities[i];
            var visible = VisibleEnd(previous, opportunity.Index);
            if (estimate + Measure(previous, visible, !opportunity.IsMandatory) > limit)
            {
                break;
            }

            best = i;
            if (opportunity.IsMandatory)
            {
                break;
            }

            estimate += Measure(previous, opportunity.Index, lineEnd: false);
            previous = opportunity.Index;
        }

        // Shaping can change across spans and cuts, so measure the line itself and step back if it grew.
        for (var i = best; i >= first; i--)
        {
            var opportunity = opportunities[i];
            if (Measure(from, VisibleEnd(from, opportunity.Index), !opportunity.IsMandatory) <= limit)
            {
                return (opportunity.Index, opportunity.IsMandatory);
            }
        }

        return (0, false);
    }

    private int VisibleEnd(int from, int end)
    {
        while (end > from && (IsHangingSpace(_text[end - 1]) || LineTerminators.Contains(_text[end - 1], StringComparison.Ordinal)))
        {
            end--;
        }

        return end;
    }

    private double Measure(int from, int to, bool lineEnd) => Shape(from, to, lineEnd).Sum(static p => Width(p.Run, p.Span));

    private static double Width(GlyphRun run, InlineSpan span) =>
        run.Glyphs.Sum(static g => (long)g.AdvanceX) * span.Style.FontSize.Points / run.Font.UnitsPerEm;

    // One shaped run per span that intersects the range. A line that ends at a soft hyphen shows a hyphen.
    private List<(InlineSpan Span, GlyphRun Run)> Shape(int from, int to, bool lineEnd)
    {
        var pieces = new List<(InlineSpan, GlyphRun)>();
        for (var i = 0; i < _spans.Count; i++)
        {
            var span = _spans[i];
            var start = Math.Max(from, _starts[i]);
            var end = Math.Min(to, _starts[i] + span.Text.Length);
            if (start >= end)
            {
                continue;
            }

            var text = Clean(_text.AsSpan(start, end - start));
            if (lineEnd && end == to && _text[to - 1] == SoftHyphen)
            {
                text += '-';
            }

            if (text.Length > 0)
            {
                pieces.Add((span, Space(_shaper.Shape(text, span.Font), span)));
            }
        }

        return pieces;
    }

    // Soft hyphens and zero-width spaces only mark break opportunities; many fonts would paint them.
    private static string Clean(ReadOnlySpan<char> text)
    {
        var clean = new System.Text.StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c is not (SoftHyphen or ZeroWidthSpace) && !LineTerminators.Contains(c, StringComparison.Ordinal))
            {
                clean.Append(c);
            }
        }

        return clean.ToString();
    }

    // Letter spacing widens the last glyph of every cluster.
    private static GlyphRun Space(GlyphRun run, InlineSpan span)
    {
        var units = (int)Math.Round(span.Style.LetterSpacing.Points * run.Font.UnitsPerEm / span.Style.FontSize.Points);
        if (units == 0)
        {
            return run;
        }

        var glyphs = run.Glyphs.ToArray();
        for (var i = 0; i < glyphs.Length; i++)
        {
            if (i == glyphs.Length - 1 || glyphs[i + 1].ClusterIndex != glyphs[i].ClusterIndex)
            {
                glyphs[i] = glyphs[i] with { AdvanceX = glyphs[i].AdvanceX + units };
            }
        }

        return new GlyphRun(run.Text, run.Font, glyphs);
    }

    private LineFragment Line(int from, int end, bool mandatory, double width, ResolvedStyle style)
    {
        var visible = VisibleEnd(from, end);

        // A space at a soft wrap stays in the PDF, so that readers see two words.
        var painted = !mandatory && visible < end && _text[visible] == ' ' ? visible + 1 : visible;
        var pieces = Shape(from, painted, !mandatory);
        var free = width - Measure(from, visible, !mandatory);
        if (style.Align == Model.TextAlign.Justify && !mandatory && end < _text.Length && free > 0)
        {
            Justify(pieces, visible - from, free);
        }

        var x = style.Align switch
        {
            Model.TextAlign.Center => Math.Max(0, free) / 2,
            Model.TextAlign.End => Math.Max(0, free),
            _ => 0,
        };

        // An empty line takes its height from the span it is in.
        InlineSpan[] styles = pieces.Count > 0
            ? [.. pieces.Select(static p => p.Span)]
            : [SpanAt(from)];
        var extents = styles.Select(Extent).ToArray();
        var above = extents.Max(static e => e.Above);
        var height = above + extents.Max(static e => e.Below);

        var spans = new List<SpanFragment>(pieces.Count);
        foreach (var (span, run) in pieces)
        {
            spans.Add(new SpanFragment(x, above, run, span.Style.FontSize.Points, span.Style.Color, span));
            x += Width(run, span);
        }

        var text = Clean(_text.AsSpan(from, visible - from));
        if (!mandatory && visible > from && _text[visible - 1] == SoftHyphen)
        {
            text += '-';
        }

        return new LineFragment(text, height, spans);
    }

    // How far a span reaches above and below the baseline, with the line height spread evenly around the font.
    private static (double Above, double Below) Extent(InlineSpan span)
    {
        var scale = span.Style.FontSize.Points / span.Font.UnitsPerEm;
        var lineHeight = span.Style.FontSize.Points * span.Style.LineHeight;
        var (ascent, descent) = (span.Font.Ascender * scale, -span.Font.Descender * scale);
        var above = ((lineHeight - ascent - descent) / 2) + ascent;
        return (above, lineHeight - above);
    }

    // Shares the free width between the spaces before the given text position.
    private static void Justify(List<(InlineSpan Span, GlyphRun Run)> pieces, int visibleLength, double free)
    {
        var spaces = new List<(int Piece, int Glyph)>();
        var offset = 0;
        for (var p = 0; p < pieces.Count; p++)
        {
            var run = pieces[p].Run;
            for (var g = 0; g < run.Glyphs.Count; g++)
            {
                var cluster = run.Glyphs[g].ClusterIndex;
                if (run.Text[cluster] == ' ' && offset + cluster < visibleLength)
                {
                    spaces.Add((p, g));
                }
            }

            offset += run.Text.Length;
        }

        foreach (var group in spaces.GroupBy(static s => s.Piece))
        {
            var (span, run) = pieces[group.Key];
            var units = free / spaces.Count * run.Font.UnitsPerEm / span.Style.FontSize.Points;
            var glyphs = run.Glyphs.ToArray();
            var count = 0;
            foreach (var (_, glyph) in group)
            {
                var extra = (int)Math.Round(units * (count + 1)) - (int)Math.Round(units * count);
                glyphs[glyph] = glyphs[glyph] with { AdvanceX = glyphs[glyph].AdvanceX + extra };
                count++;
            }

            pieces[group.Key] = (span, new GlyphRun(run.Text, run.Font, glyphs));
        }
    }
}
