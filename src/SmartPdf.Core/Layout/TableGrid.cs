using System.Globalization;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Places the cells of a table into a rectangular grid, honouring spans.</summary>
internal sealed record TableGrid
{
    // More cannot be read on a page, and every row is filled up to the widest one.
    private const int MaximumColumns = 200;

    internal required IReadOnlyList<TableTrack> Columns { get; init; }

    internal required IReadOnlyList<TableGridRow> Rows { get; init; }

    internal required int HeaderRows { get; init; }

    internal required int HeaderColumns { get; init; }

    internal required int FooterRows { get; init; }

    internal static TableGrid Create(Table table, string path, DiagnosticBag diagnostics)
    {
        var rows = ReadRows(table, path, diagnostics);
        var declared = table.Columns;
        if (declared.Count > MaximumColumns)
        {
            Report(diagnostics, path + "/columns", "A table has at most 200 columns.");
        }

        var count = declared.Count > 0 ? Math.Min(declared.Count, MaximumColumns) : Widest(rows);
        var headerRows = Count(table.HeaderRows, rows.Count, path + "/headerRows", diagnostics);
        var footerRows = Count(table.FooterRows, rows.Count - headerRows, path + "/footerRows", diagnostics);
        var footerStart = rows.Count - footerRows;
        var tracks = new TableTrack[count];
        for (var i = 0; i < count; i++)
        {
            tracks[i] = declared.Count > 0
                ? Usable(declared[i], string.Create(CultureInfo.InvariantCulture, $"{path}/columns/{i}"), diagnostics)
                : TableTrack.Fr();
        }

        var taken = new HashSet<(int Row, int Column)>();
        var placed = new List<TableGridRow>(rows.Count);
        for (var r = 0; r < rows.Count; r++)
        {
            var (row, rowPath) = rows[r];
            // A row span stays in its header, body or footer.
            var (sectionEnd, spanLimit) = r < headerRows ? (headerRows, "header rows left")
                : r < footerStart ? (footerStart, "rows left")
                : (rows.Count, "footer rows left");
            var cells = new List<TableGridCell>();
            var column = 0;
            var source = row.Cells ?? [];
            for (var i = 0; i < source.Count; i++)
            {
                var cellPath = string.Create(CultureInfo.InvariantCulture, $"{rowPath}/cells/{i}");
                if (source[i] is not { } cell)
                {
                    diagnostics.Error("SPDF-LAY-006", cellPath, "A cell is missing.", "Remove the empty entry.");
                    continue;
                }

                while (column < count && taken.Contains((r, column)))
                {
                    column++;
                }

                if (column >= count)
                {
                    Report(diagnostics, cellPath, "The row has no column left for this cell.");
                    continue;
                }

                var free = 1;
                while (column + free < count && !taken.Contains((r, column + free)))
                {
                    free++;
                }

                var columnSpan = Span(cell.ColSpan, free, cellPath + "/colSpan", "columns left in the row", diagnostics);
                var rowSpan = Span(cell.RowSpan, sectionEnd - r, cellPath + "/rowSpan", spanLimit, diagnostics);
                for (var y = 0; y < rowSpan; y++)
                {
                    for (var x = 0; x < columnSpan; x++)
                    {
                        taken.Add((r + y, column + x));
                    }
                }

                cells.Add(new TableGridCell(cell, cellPath, column, columnSpan, rowSpan));
                column += columnSpan;
            }

            // Every table is rectangular, so that its tags say which cell belongs to which column.
            for (var x = 0; x < count; x++)
            {
                if (taken.Add((r, x)))
                {
                    cells.Add(new TableGridCell(null, rowPath, x, 1, 1));
                }
            }

            cells.Sort(static (a, b) => a.Column.CompareTo(b.Column));
            placed.Add(new TableGridRow(row, rowPath, cells));
        }

        return new TableGrid
        {
            Columns = tracks,
            Rows = placed,
            HeaderRows = headerRows,
            FooterRows = footerRows,
            HeaderColumns = Count(table.HeaderColumns, count, path + "/headerColumns", diagnostics),
        };
    }

    private static List<(TableRow Row, string Path)> ReadRows(Table table, string path, DiagnosticBag diagnostics)
    {
        var source = table.Rows ?? [];
        var rows = new List<(TableRow, string)>(source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            var rowPath = string.Create(CultureInfo.InvariantCulture, $"{path}/rows/{i}");
            if (source[i] is { } row)
            {
                rows.Add((row, rowPath));
            }
            else
            {
                diagnostics.Error("SPDF-LAY-006", rowPath, "A row is missing.", "Remove the empty entry.");
            }
        }

        return rows;
    }

    // The columns the widest row needs, counting those covered by row spans from above.
    private static int Widest(List<(TableRow Row, string Path)> rows)
    {
        var taken = new HashSet<(int Row, int Column)>();
        var widest = 0;
        for (var r = 0; r < rows.Count; r++)
        {
            var column = 0;
            foreach (var cell in (rows[r].Row.Cells ?? []).Where(static c => c is not null))
            {
                while (taken.Contains((r, column)))
                {
                    column++;
                }

                if (column >= MaximumColumns)
                {
                    break;
                }

                var columnSpan = Math.Clamp(cell.ColSpan ?? 1, 1, MaximumColumns);
                var rowSpan = Math.Clamp(cell.RowSpan ?? 1, 1, rows.Count - r);
                for (var y = 0; y < rowSpan; y++)
                {
                    for (var x = 0; x < columnSpan && column + x < MaximumColumns; x++)
                    {
                        taken.Add((r + y, column + x));
                    }
                }

                column = Math.Min(MaximumColumns, column + columnSpan);
                widest = Math.Max(widest, column);
            }
        }

        return widest;
    }

    private static TableTrack Usable(TableTrack track, string path, DiagnosticBag diagnostics)
    {
        if (track.Kind == TableTrackKind.Auto || track.Value is >= 0 and <= BlockMeasurer.Limit)
        {
            return track;
        }

        diagnostics.Error("SPDF-LAY-003", path, "The value cannot be used.", "Use a width or weight from 0 to 14400.");
        return TableTrack.Auto with { Align = track.Align };
    }

    private static int Count(int value, int maximum, string path, DiagnosticBag diagnostics)
    {
        if (value < 0 || value > maximum)
        {
            Report(diagnostics, path, string.Create(CultureInfo.InvariantCulture, $"Use a number from 0 to {maximum}."));
        }

        return Math.Clamp(value, 0, maximum);
    }

    private static int Span(int? value, int maximum, string path, string limit, DiagnosticBag diagnostics)
    {
        var span = value ?? 1;
        if (span < 1 || span > maximum)
        {
            Report(diagnostics, path, string.Create(CultureInfo.InvariantCulture, $"A span is from 1 to the {maximum} {limit}."));
        }

        return Math.Clamp(span, 1, maximum);
    }

    private static void Report(DiagnosticBag diagnostics, string path, string message) => diagnostics.Error(
        "SPDF-LAY-007", path, message, "Make the spans and the number of cells match the columns.", "LAY-002/R1");
}
