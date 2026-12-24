namespace SmartPdf.Core.Layout;

/// <summary>A row of a measured table.</summary>
internal sealed record MeasuredTableRow
{
    internal required string Path { get; init; }

    internal required StructureTag Tag { get; init; }

    /// <summary>The height of a row whose cells all cover other rows too.</summary>
    internal required double MinimumHeight { get; init; }

    internal double Height { get; init; }

    internal required IReadOnlyList<MeasuredTableCell> Cells { get; init; }

    /// <summary>
    /// Gives rows their heights and cells the height of the rows they cover. No row span may leave
    /// <paramref name="rows"/>.
    /// </summary>
    internal static MeasuredTableRow[] Arrange(IReadOnlyList<MeasuredTableRow> rows)
    {
        var natural = rows
            .Select(static row => row.Cells.Select(static c => (c.Content with { FixedHeight = null }).Height).ToArray())
            .ToArray();
        var heights = rows
            .Select((row, r) => row.Cells.Zip(natural[r])
                .Where(static pair => pair.First.RowSpan == 1)
                .Select(static pair => pair.Second)
                .DefaultIfEmpty(row.MinimumHeight)
                .Max())
            .ToArray();

        // A cell over several rows makes the last of them taller if they are too low for it.
        var spanning = Enumerable.Range(0, rows.Count)
            .SelectMany(r => rows[r].Cells.Select((cell, i) => (Cell: cell, Row: r, Height: natural[r][i])))
            .Where(static s => s.Cell.RowSpan > 1)
            .OrderBy(static s => s.Row + s.Cell.RowSpan);
        foreach (var (cell, r, height) in spanning)
        {
            var covered = heights.Skip(r).Take(cell.RowSpan).Sum();
            heights[r + cell.RowSpan - 1] += Math.Max(0, height - covered);
        }

        return
        [
            .. rows.Select((row, r) => row with
            {
                Height = heights[r],
                Cells =
                [
                    .. row.Cells.Select(c => c with { Content = c.Content with { FixedHeight = heights.Skip(r).Take(c.RowSpan).Sum() } }),
                ],
            }),
        ];
    }
}
