using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Text;

/// <summary>Wraps shaped text into lines that fit a width, breaking where UAX #14 allows it.</summary>
internal static class WordWrapper
{
    private static readonly char[] LineTerminators = ['\r', '\n', '\v', '\f', '\u0085', '\u2028', '\u2029'];

    /// <summary>Wraps text. A word wider than a line is split between grapheme clusters.</summary>
    internal static List<TextLine> Wrap(
        string text,
        TrueTypeFont font,
        double fontSize,
        double maxWidth,
        ITextShaper shaper,
        ShapingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(shaper);
        ThrowUnlessPositive(fontSize, nameof(fontSize));
        ThrowUnlessPositive(maxWidth, nameof(maxWidth));

        var lines = new List<TextLine>();
        var opportunities = new List<int>();
        var start = 0;

        foreach (var opportunity in LineBreaker.Opportunities(text))
        {
            if (!opportunity.IsMandatory)
            {
                opportunities.Add(opportunity.Index - start);
                continue;
            }

            var paragraph = text[start..opportunity.Index].TrimEnd(LineTerminators);
            opportunities.Add(paragraph.Length);
            WrapParagraph(paragraph, start, opportunities);
            opportunities.Clear();
            start = opportunity.Index;
        }

        return lines;

        TextLine Line(string lineText, int lineStart)
        {
            var run = shaper.Shape(lineText, font, options);
            var units = run.Glyphs.Sum(static g => (long)g.AdvanceX);
            return new TextLine(lineStart, run, units * fontSize / font.UnitsPerEm);
        }

        void WrapParagraph(string paragraph, int paragraphStart, List<int> breaks)
        {
            if (paragraph.Length == 0)
            {
                lines.Add(Line(paragraph, paragraphStart));
                return;
            }

            // advance[i] is the width, in font units, of the clusters that start before index i.
            var advance = new long[paragraph.Length + 1];
            var isCluster = new bool[paragraph.Length + 1];
            isCluster[^1] = true;
            foreach (var glyph in shaper.Shape(paragraph, font, options).Glyphs)
            {
                advance[glyph.ClusterIndex + 1] += glyph.AdvanceX;
                isCluster[glyph.ClusterIndex] = true;
            }

            for (var i = 1; i < advance.Length; i++)
            {
                advance[i] += advance[i - 1];
            }

            // A line can only end between the shaper's clusters.
            breaks.RemoveAll(index => !isCluster[index]);
            var splits = GraphemeSegmenter.Boundaries(paragraph);
            splits.RemoveAll(index => !isCluster[index]);

            var from = 0;
            var nextBreak = 0;
            var nextSplit = 0;
            while (from < paragraph.Length)
            {
                while (breaks[nextBreak] <= from)
                {
                    nextBreak++;
                }

                while (splits[nextSplit] <= from)
                {
                    nextSplit++;
                }

                // Prefer a break opportunity, then a split inside the word, then a single cluster that overflows.
                var (end, line) = Fit(breaks, nextBreak, int.MaxValue)
                    ?? Fit(splits, nextSplit, breaks[nextBreak])
                    ?? (splits[nextSplit], Line(paragraph[from..VisibleEnd(splits[nextSplit])], paragraphStart + from));
                lines.Add(line);

                // White space after a split belongs to the line before it.
                from = end;
                while (from < paragraph.Length && IsHangingSpace(paragraph[from]))
                {
                    from++;
                }
            }

            (int End, TextLine Line)? Fit(List<int> ends, int first, int limit)
            {
                var last = first - 1;
                while (last + 1 < ends.Count && ends[last + 1] <= limit && Estimate(ends[last + 1]) <= maxWidth)
                {
                    last++;
                }

                // Shaping can change at the cut, so measure the line itself and step back if it grew.
                for (var i = last; i >= first; i--)
                {
                    var line = Line(paragraph[from..VisibleEnd(ends[i])], paragraphStart + from);
                    if (line.Width <= maxWidth)
                    {
                        return (ends[i], line);
                    }
                }

                return null;
            }

            double Estimate(int end) => (advance[VisibleEnd(end)] - advance[from]) * fontSize / font.UnitsPerEm;

            int VisibleEnd(int end)
            {
                while (end > from && IsHangingSpace(paragraph[end - 1]))
                {
                    end--;
                }

                return end;
            }
        }
    }

    /// <summary>White space that may hang past the end of a line. No-break spaces are not included.</summary>
    private static bool IsHangingSpace(char c) =>
        c is ' ' or '\t' or '\u1680' or (>= '\u2000' and <= '\u2006') or (>= '\u2008' and <= '\u200A') or '\u205F' or '\u3000';

    private static void ThrowUnlessPositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "Must be a positive number.");
        }
    }
}
