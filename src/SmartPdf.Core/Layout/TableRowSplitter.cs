using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Cuts rows that a page cannot hold: one row, or the rows a row span joins.</summary>
internal static class TableRowSplitter
{
    /// <summary>Cuts the rows so that the first part is at most <paramref name="available"/> high.</summary>
    /// <param name="rows">Rows that are taller than the free height of an empty page.</param>
    /// <param name="available">That free height.</param>
    /// <returns>The two parts, or <see langword="null"/> if there is no room for any content.</returns>
    internal static (MeasuredTableRow[] Above, MeasuredTableRow[] Below)? Split(IReadOnlyList<MeasuredTableRow> rows, double available)
    {
        var tops = new double[rows.Count + 1];
        for (var r = 0; r < rows.Count; r++)
        {
            tops[r + 1] = tops[r] + rows[r].Height;
        }

        // A row that a page can hold starts on the next one; a taller row is cut through.
        var crossing = 0;
        while (crossing < rows.Count - 1 && tops[crossing + 1] <= available + MeasuredBlock.Tolerance)
        {
            crossing++;
        }

        var cut = crossing > 0 && rows[crossing].Height <= available + MeasuredBlock.Tolerance ? tops[crossing] : available;
        var padding = rows.SelectMany(static r => r.Cells).Select(static c => c.Content.Padding.Vertical).DefaultIfEmpty().Max();
        if (cut <= padding + MeasuredBlock.Tolerance)
        {
            return null;
        }

        // The rest starts with the first row that reaches below the cut; the first part ends with the last above it.
        var restStart = 0;
        while (restStart < rows.Count - 1 && tops[restStart + 1] <= cut + MeasuredBlock.Tolerance)
        {
            restStart++;
        }

        var kept = tops[restStart] < cut - MeasuredBlock.Tolerance ? restStart + 1 : restStart;
        var first = new MeasuredTableRow[kept];
        var rest = Enumerable.Range(restStart, rows.Count - restStart).Select(static _ => new List<MeasuredTableCell>()).ToArray();
        for (var r = 0; r < rows.Count; r++)
        {
            if (r >= kept)
            {
                rest[r - restStart].AddRange(rows[r].Cells);
                continue;
            }

            var cells = new List<MeasuredTableCell>(rows[r].Cells.Count);
            foreach (var cell in rows[r].Cells)
            {
                if (tops[r] + cell.Content.Height <= cut + MeasuredBlock.Tolerance)
                {
                    cells.Add(cell);
                    continue;
                }

                var (above, below) = Cut(cell.Content, cut - tops[r], atTop: tops[r] <= MeasuredBlock.Tolerance);
                cells.Add(cell with { Content = above, RowSpan = kept - r });
                rest[0 + Math.Max(0, r - restStart)].Add(cell with { Content = below, RowSpan = r + cell.RowSpan - Math.Max(r, restStart) });
            }

            first[r] = rows[r] with { Height = Math.Min(tops[r + 1], cut) - tops[r], Cells = cells };
        }

        // Nothing is left if only empty space was below the cut.
        var empty = kept == rows.Count && rest.All(static cells => cells.All(static c => c.Content.Children.Count == 0));
        MeasuredTableRow[] remaining = empty
            ? []
            : MeasuredTableRow.Arrange([.. rest.Select((cells, i) => rows[restStart + i] with
            {
                Cells = [.. cells.OrderBy(static c => c.X)],
            })]);
        return (first, remaining);
    }

    // The parts of a cell above and below a height. A cell without content still is a cell, to keep the grid whole.
    private static (MeasuredStack Above, MeasuredStack Below) Cut(MeasuredStack cell, double height, bool atTop)
    {
        var content = cell with { FixedHeight = null, VerticalAlign = VerticalAlign.Top };

        // At the top of a page something has to be placed, or the rows would never end.
        var split = content.Split(height, force: atTop);
        var above = split.First as MeasuredStack ?? content with { Children = [] };
        var below = split.First is null ? content : split.Rest as MeasuredStack ?? content with { Children = [] };
        return (above with { FixedHeight = height }, below);
    }
}
