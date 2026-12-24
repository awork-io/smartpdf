namespace SmartPdf.Core.Layout;

/// <summary>Collects the lines under the text of one node, joining those of neighbouring spans with one look.</summary>
internal sealed class Underlines
{
    private readonly List<RuleLine> _lines = [];

    // Where the last span ends, including spaces that are not underlined.
    private double _end;

    internal IReadOnlyList<RuleLine> Lines => _lines;

    /// <summary>Adds the line under a placed span.</summary>
    /// <param name="span">The span.</param>
    /// <param name="visibleWidth">Its width without the spaces at its end.</param>
    internal void Add(SpanFragment span, double visibleWidth)
    {
        var font = span.Run.Font;
        var scale = span.FontSize / font.UnitsPerEm;
        var top = span.Baseline - (font.UnderlinePosition * scale);
        var thickness = font.UnderlineThickness * scale;
        var joins = _lines.Count > 0
            && Math.Abs(_end - span.X) <= MeasuredBlock.Tolerance
            && _lines[^1].Color == span.Color
            && Math.Abs(_lines[^1].Bounds.Y - top) <= MeasuredBlock.Tolerance
            && Math.Abs(_lines[^1].Bounds.Height - thickness) <= MeasuredBlock.Tolerance;
        _end = span.X + (span.Run.Glyphs.Sum(static g => (long)g.AdvanceX) * scale);
        if (visibleWidth <= 0)
        {
            return;
        }

        if (joins)
        {
            var line = _lines[^1].Bounds;
            _lines[^1] = _lines[^1] with { Bounds = line with { Width = span.X + visibleWidth - line.X } };
        }
        else
        {
            var bounds = new LayoutRect { X = span.X, Y = top, Width = visibleWidth, Height = thickness };
            _lines.Add(new RuleLine(bounds, span.Color));
        }
    }
}
