using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>The lines of a table on one page. A cell with its own line replaces the table's lines along its edges.</summary>
/// <param name="table">The table.</param>
/// <param name="area">The part of the page the rows cover.</param>
/// <param name="cells">The placed cells.</param>
internal sealed class TableRules(MeasuredTable table, LayoutRect area, IReadOnlyList<(LayoutRect Bounds, Border? Border)> cells)
{
    private readonly (LayoutRect Bounds, Border Border)[] _own =
        [.. cells.Where(static c => c.Border is not null).Select(static c => (c.Bounds, c.Border!))];

    private readonly List<RuleLine> _rules = [];

    private double Right => area.X + area.Width;

    private double Bottom => area.Y + area.Height;

    internal IReadOnlyList<RuleLine> Create()
    {
        foreach (var (bounds, _) in cells)
        {
            var (right, bottom) = (bounds.X + bounds.Width, bounds.Y + bounds.Height);
            if (table.RowBorder is { } below && bottom < Bottom - MeasuredBlock.Tolerance)
            {
                Horizontal(below, bounds.X, right, bottom, bottom - (below.Width.Points / 2));
            }

            if (table.ColumnBorder is { } after && right < Right - MeasuredBlock.Tolerance)
            {
                Vertical(after, bounds.Y, bottom, right, right - (after.Width.Points / 2));
            }
        }

        if (table.Border is { } outer)
        {
            var thickness = outer.Width.Points;
            Horizontal(outer, area.X, Right, area.Y, area.Y);
            Horizontal(outer, area.X, Right, Bottom, Bottom - thickness);
            Vertical(outer, area.Y, Bottom, area.X, area.X);
            Vertical(outer, area.Y, Bottom, Right, Right - thickness);
        }

        foreach (var (bounds, border) in _own)
        {
            Around(bounds, border);
        }

        return _rules;
    }

    private static bool Same(double a, double b) => Math.Abs(a - b) <= MeasuredBlock.Tolerance;

    // What is left of a line after taking out the given stretches.
    private static List<(double From, double To)> Without(double from, double to, IEnumerable<(double From, double To)> taken)
    {
        var left = new List<(double From, double To)>();
        foreach (var (start, end) in taken.OrderBy(static t => t.From))
        {
            if (start > from + MeasuredBlock.Tolerance)
            {
                left.Add((from, Math.Min(start, to)));
            }

            from = Math.Max(from, end);
        }

        if (to > from + MeasuredBlock.Tolerance)
        {
            left.Add((from, to));
        }

        return left;
    }

    // A horizontal table line at "edge", painted with its top at "top".
    private void Horizontal(Border line, double from, double to, double edge, double top)
    {
        var taken = _own
            .Where(o => Same(o.Bounds.Y, edge) || Same(o.Bounds.Y + o.Bounds.Height, edge))
            .Select(static o => (o.Bounds.X, o.Bounds.X + o.Bounds.Width));
        foreach (var (start, end) in Without(from, to, taken))
        {
            Add(start, top, end - start, line.Width.Points, line.Color);
        }
    }

    private void Vertical(Border line, double from, double to, double edge, double left)
    {
        var taken = _own
            .Where(o => Same(o.Bounds.X, edge) || Same(o.Bounds.X + o.Bounds.Width, edge))
            .Select(static o => (o.Bounds.Y, o.Bounds.Y + o.Bounds.Height));
        foreach (var (start, end) in Without(from, to, taken))
        {
            Add(left, start, line.Width.Points, end - start, line.Color);
        }
    }

    // Lines are centred on the edges of the cell, but stay inside the table, and close at the corners.
    private void Around(LayoutRect cell, Border border)
    {
        var thickness = border.Width.Points;
        if (thickness <= 0)
        {
            return;
        }

        var left = Math.Max(area.X, cell.X - (thickness / 2));
        var right = Math.Min(Right, cell.X + cell.Width + (thickness / 2));
        foreach (var edge in (double[])[cell.Y, cell.Y + cell.Height])
        {
            var top = Math.Clamp(edge - (thickness / 2), area.Y, Math.Max(area.Y, Bottom - thickness));
            Add(left, top, right - left, thickness, border.Color);
        }

        var above = Math.Max(area.Y, cell.Y - (thickness / 2));
        var below = Math.Min(Bottom, cell.Y + cell.Height + (thickness / 2));
        foreach (var edge in (double[])[cell.X, cell.X + cell.Width])
        {
            var start = Math.Clamp(edge - (thickness / 2), area.X, Math.Max(area.X, Right - thickness));
            Add(start, above, thickness, below - above, border.Color);
        }
    }

    private void Add(double x, double y, double width, double height, Color color) =>
        _rules.Add(new RuleLine(new LayoutRect { X = x, Y = y, Width = width, Height = height }, color));
}
