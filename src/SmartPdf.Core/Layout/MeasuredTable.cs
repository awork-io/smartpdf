using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A table. It can be cut between rows that no row span joins, and then repeats its header rows.</summary>
internal sealed record MeasuredTable : MeasuredBlock
{
    internal required StructureTag Tag { get; init; }

    internal required IReadOnlyList<MeasuredTableRow> Header { get; init; }

    /// <summary>The rows below the header, grouped where row spans join them.</summary>
    internal required IReadOnlyList<IReadOnlyList<MeasuredTableRow>> Body { get; init; }

    /// <summary>Whether this part continues a table from the page before.</summary>
    internal bool Continued { get; init; }

    internal Border? Border { get; init; }

    internal Border? RowBorder { get; init; }

    internal Border? ColumnBorder { get; init; }

    internal override double Height => HeightOf(Header) + Body.Sum(HeightOf);

    internal override Fragment Place(double x, double y)
    {
        var height = Height;
        var rows = new List<Fragment>();
        var rules = new List<RuleLine>();
        var top = y;
        foreach (var row in Header.Concat(Body.SelectMany(static g => g)))
        {
            rows.Add(new BoxFragment
            {
                NodePath = row.Path,
                Kind = "tableRow",
                Bounds = new LayoutRect { X = x, Y = top, Width = Width, Height = row.Height },
                Tag = row.Tag,
                Repeated = Continued && rows.Count < Header.Count,
                Children = [.. row.Cells.Select(c => c.Content.Place(x + c.X, top))],
            });

            foreach (var cell in row.Cells)
            {
                var (left, width, cellHeight) = (x + cell.X, cell.Content.Width, cell.Content.Height);
                if (RowBorder is { } below && top + cellHeight < y + height - Tolerance)
                {
                    var thickness = below.Width.Points;
                    rules.Add(Rule(left, top + cellHeight - (thickness / 2), width, thickness, below.Color));
                }

                if (ColumnBorder is { } after && left + width < x + Width - Tolerance)
                {
                    var thickness = after.Width.Points;
                    rules.Add(Rule(left + width - (thickness / 2), top, thickness, cellHeight, after.Color));
                }
            }

            top += row.Height;
        }

        if (Border is { } outer)
        {
            var thickness = outer.Width.Points;
            rules.Add(Rule(x, y, Width, thickness, outer.Color));
            rules.Add(Rule(x, y + height - thickness, Width, thickness, outer.Color));
            rules.Add(Rule(x, y, thickness, height, outer.Color));
            rules.Add(Rule(x + Width - thickness, y, thickness, height, outer.Color));
        }

        return new BoxFragment
        {
            NodePath = Path,
            Kind = Kind,
            Bounds = new LayoutRect { X = x, Y = y, Width = Width, Height = height },
            BreakReason = Reason,
            Overflow = Overflow,
            Tag = Tag,
            Children = rows,
            Rules = rules,
        };
    }

    protected override MeasuredSplit SplitContent(double available, bool force)
    {
        var count = 0;
        var height = HeightOf(Header);
        while (count < Body.Count && height + HeightOf(Body[count]) <= available + Tolerance)
        {
            height += HeightOf(Body[count++]);
        }

        var overflow = Overflow;
        if (count == 0)
        {
            if (!force || Body.Count == 0)
            {
                return base.SplitContent(available, force);
            }

            count = 1;
            overflow = true;
        }

        var first = this with { Body = [.. Body.Take(count)], Overflow = overflow };
        var rest = count == Body.Count
            ? null
            : this with { Body = [.. Body.Skip(count)], Continued = true, Reason = BreakReason.Continued, BreakBefore = false, Overflow = false };
        return new MeasuredSplit(first, rest);
    }

    private static double HeightOf(IReadOnlyList<MeasuredTableRow> rows) => rows.Sum(static r => r.Height);

    private static RuleLine Rule(double x, double y, double width, double height, Color color) =>
        new(new LayoutRect { X = x, Y = y, Width = width, Height = height }, color);
}
