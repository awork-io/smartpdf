using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Sizes the columns, cells and rows of a table.</summary>
internal sealed class TableMeasurer(BlockMeasurer measurer, DiagnosticBag diagnostics)
{
    // Room for rounding, so that a column sized to its text never wraps it.
    private const double Slack = 0.01;

    private static readonly Spacing DefaultPadding = new(4, 6, 4, 6);

    /// <summary>The table, or <see langword="null"/> if it has no cells.</summary>
    internal MeasuredTable? Table(Table table, string path, double width, double maxHeight, int depth)
    {
        var grid = TableGrid.Create(table, path, diagnostics);
        if (grid.Columns.Count == 0 || grid.Rows.Count == 0)
        {
            return null;
        }

        var padding = Padding(table, path);
        var (minimum, maximum) = ContentLimits(table, grid, padding, path, depth);
        var columns = ColumnSizing.Widths(grid.Columns, minimum, maximum, width);
        var tableWidth = columns.Sum();

        var tag = new StructureTag(path, path, StructureRole.Table);
        var head = new StructureTag(path + "#head", path, StructureRole.THead) { Parent = tag };
        var body = new StructureTag(path + "#body", path, StructureRole.TBody) { Parent = tag };

        var rowTags = grid.Rows
            .Select((row, r) => new StructureTag(row.Path, row.Path, StructureRole.TR) { Parent = r < grid.HeaderRows ? head : body })
            .ToArray();
        var cells = new MeasuredStack[grid.Rows.Count][];
        var heights = new double[grid.Rows.Count];
        for (var r = 0; r < grid.Rows.Count; r++)
        {
            var row = grid.Rows[r];
            cells[r] = [.. row.Cells.Select(cell => Cell(table, grid, r, cell, rowTags[r], columns, path, padding, maxHeight, depth))];
            heights[r] = row.Cells.Zip(cells[r])
                .Where(static pair => pair.First.RowSpan == 1)
                .Select(static pair => pair.Second.Height)
                .DefaultIfEmpty(padding.Vertical)
                .Max();
        }

        // A cell over several rows makes the last of them taller if they are too low for it.
        var spanning = Enumerable.Range(0, grid.Rows.Count)
            .SelectMany(r => grid.Rows[r].Cells.Select((cell, i) => (Cell: cell, Row: r, Height: cells[r][i].Height)))
            .Where(static s => s.Cell.RowSpan > 1)
            .OrderBy(static s => s.Row + s.Cell.RowSpan);
        foreach (var (cell, r, height) in spanning)
        {
            var covered = heights.Skip(r).Take(cell.RowSpan).Sum();
            heights[r + cell.RowSpan - 1] += Math.Max(0, height - covered);
        }

        var rows = new MeasuredTableRow[grid.Rows.Count];
        for (var r = 0; r < grid.Rows.Count; r++)
        {
            var row = grid.Rows[r];
            var x = new double[columns.Length];
            for (var i = 1; i < columns.Length; i++)
            {
                x[i] = x[i - 1] + columns[i - 1];
            }

            rows[r] = new MeasuredTableRow
            {
                Path = row.Path,
                Tag = rowTags[r],
                Height = heights[r],
                Cells =
                [
                    .. row.Cells.Select((cell, i) => new MeasuredTableCell(
                        x[cell.Column], cells[r][i] with { FixedHeight = heights.Skip(r).Take(cell.RowSpan).Sum() })),
                ],
            };
        }

        var style = table.Style;
        return new MeasuredTable
        {
            Path = path,
            Kind = "table",
            Width = tableWidth,
            Overflow = tableWidth > width + MeasuredBlock.Tolerance,
            Tag = tag,
            Header = rows[..grid.HeaderRows],
            Body = Groups(grid, rows),
            Border = Line(style?.Border, path + "/style/border"),
            RowBorder = Line(style?.RowBorder, path + "/style/rowBorder"),
            ColumnBorder = Line(style?.ColumnBorder, path + "/style/columnBorder"),
        };
    }

    /// <summary>The narrowest and the widest useful width of a table.</summary>
    internal (double Minimum, double Maximum) Widths(Table table, string path, int depth)
    {
        // Problems are reported when the table is measured.
        var grid = TableGrid.Create(table, path, new DiagnosticBag());
        if (grid.Columns.Count == 0 || grid.Rows.Count == 0)
        {
            return (0, 0);
        }

        var (minimum, maximum) = ContentLimits(table, grid, Padding(table, path), path, depth);
        var least = grid.Columns.Select((c, i) => c.Kind == TableTrackKind.Fixed ? c.Value : minimum[i]).Sum();
        var most = grid.Columns.Select((c, i) => c.Kind == TableTrackKind.Fixed ? c.Value : maximum[i]).Sum();
        return (least, most);
    }

    // The rows of a row span are one group and are never separated.
    private static List<IReadOnlyList<MeasuredTableRow>> Groups(TableGrid grid, MeasuredTableRow[] rows)
    {
        var groups = new List<IReadOnlyList<MeasuredTableRow>>();
        var start = grid.HeaderRows;
        var end = start;
        for (var r = start; r < rows.Length; r++)
        {
            end = grid.Rows[r].Cells.Select(c => r + c.RowSpan).Append(end).Max();
            if (end == r + 1)
            {
                groups.Add(rows[start..end]);
                start = end;
            }
        }

        return groups;
    }

    private Border? Line(Border? border, string path)
    {
        if (border is null)
        {
            return null;
        }

        var width = measurer.Size(border.Width, path + "/width");
        return width > 0 ? border with { Width = Length.Pt(width) } : null;
    }

    private Spacing Padding(Table table, string path) => table.Style?.CellPadding is { } padding
        ? measurer.Sides(padding, path + "/style/cellPadding")
        : DefaultPadding;

    private IReadOnlyList<TextLayer> Layers(Table table, TableGrid grid, int row, TableGridCell cell, string path)
    {
        var gridRow = grid.Rows[row];
        var align = grid.Columns[cell.Column].Align;
        return
        [
            .. measurer.Layers,
            new TextLayer(table.Style?.Text, path + "/style/text"),
            new TextLayer(row < grid.HeaderRows ? table.Style?.HeaderText : null, path + "/style/headerText"),
            new TextLayer(align is null ? null : new TextStyle { Align = align }, path + "/columns"),
            new TextLayer(gridRow.Row.Style, gridRow.Path + "/style"),
            new TextLayer(cell.Cell?.Style, cell.Path + "/style"),
        ];
    }

    // For each column the width of its longest word and of its widest content.
    private (double[] Minimum, double[] Maximum) ContentLimits(
        Table table,
        TableGrid grid,
        Spacing padding,
        string path,
        int depth)
    {
        var minimum = new double[grid.Columns.Count];
        var maximum = new double[grid.Columns.Count];

        // Fixed columns need no content sizes.
        if (grid.Columns.All(static c => c.Kind == TableTrackKind.Fixed))
        {
            return (minimum, maximum);
        }

        var outer = measurer.Layers;
        var spanning = new List<(TableGridCell Cell, double Minimum, double Maximum)>();
        for (var r = 0; r < grid.Rows.Count; r++)
        {
            foreach (var cell in grid.Rows[r].Cells.Where(static c => c.Cell is not null))
            {
                measurer.Layers = Layers(table, grid, r, cell, path);
                var (least, most) = new ContentWidths(measurer).Of(cell.Cell!.Content, cell.Path + "/content", depth + 1);
                measurer.Layers = outer;
                least += padding.Horizontal + Slack;
                most += padding.Horizontal + Slack;
                if (cell.ColumnSpan == 1)
                {
                    minimum[cell.Column] = Math.Max(minimum[cell.Column], least);
                    maximum[cell.Column] = Math.Max(maximum[cell.Column], most);
                }
                else
                {
                    spanning.Add((cell, least, most));
                }
            }
        }

        foreach (var (cell, least, most) in spanning)
        {
            Widen(minimum, grid, cell, least);
            Widen(maximum, grid, cell, most);
        }

        return (minimum, maximum);
    }

    // Shares what a spanning cell is missing between its columns that can grow.
    private static void Widen(double[] widths, TableGrid grid, TableGridCell cell, double needed)
    {
        var covered = Enumerable.Range(cell.Column, cell.ColumnSpan).ToArray();
        var growing = covered.Where(i => grid.Columns[i].Kind != TableTrackKind.Fixed).ToArray();
        var have = covered.Sum(i => grid.Columns[i].Kind == TableTrackKind.Fixed ? grid.Columns[i].Value : widths[i]);
        if (growing.Length == 0 || needed <= have)
        {
            return;
        }

        foreach (var i in growing)
        {
            widths[i] += (needed - have) / growing.Length;
        }
    }

    private MeasuredStack Cell(
        Table table,
        TableGrid grid,
        int row,
        TableGridCell cell,
        StructureTag rowTag,
        double[] columns,
        string path,
        Spacing padding,
        double maxHeight,
        int depth)
    {
        var header = row < grid.HeaderRows;
        var rowHeader = !header && cell.Column < grid.HeaderColumns;
        var width = columns.Skip(cell.Column).Take(cell.ColumnSpan).Sum();
        var background = cell.Cell?.Background
            ?? grid.Rows[row].Row.Background
            ?? (header ? table.Style?.HeaderBackground
                : (row - grid.HeaderRows) % 2 == 1 ? table.Style?.AlternateRowBackground
                : null);

        // An empty cell in a header position is not a header of anything.
        var isHeader = (header || rowHeader) && cell.Cell is not null;
        var attributes = new CosDictionary { ["O"] = new CosName("Table") };
        if (isHeader)
        {
            attributes["Scope"] = new CosName(header ? "Column" : "Row");
        }

        if (cell.ColumnSpan > 1)
        {
            attributes["ColSpan"] = new CosInteger(cell.ColumnSpan);
        }

        if (cell.RowSpan > 1)
        {
            attributes["RowSpan"] = new CosInteger(cell.RowSpan);
        }

        var key = cell.Cell is null ? $"{cell.Path}#empty{cell.Column}" : cell.Path;
        var outer = measurer.Layers;
        measurer.Layers = Layers(table, grid, row, cell, path);
        var content = measurer.Blocks(
            cell.Cell?.Content, cell.Path + "/content", Math.Max(0, width - padding.Horizontal), maxHeight, depth + 1);
        measurer.Layers = outer;

        return new MeasuredStack
        {
            Path = cell.Path,
            Kind = "tableCell",
            Width = width,
            Padding = padding,
            Overflow = width - padding.Horizontal < 0,
            Decoration = background is null ? BoxDecoration.None : BoxDecoration.None with { Background = background },
            Tag = new StructureTag(key, cell.Path, isHeader ? StructureRole.TH : StructureRole.TD)
            {
                Parent = rowTag,
                Attributes = attributes.Count > 1 ? attributes : null,
            },
            Children = content,
        };
    }
}
