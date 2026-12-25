using System.Globalization;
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

        var tag = new StructureTag(path, path, StructureRole.Table) { Attributes = Summary(table) };
        var head = new StructureTag(path + "#head", path, StructureRole.THead) { Parent = tag };
        var body = new StructureTag(path + "#body", path, StructureRole.TBody) { Parent = tag };
        var foot = new StructureTag(path + "#foot", path, StructureRole.TFoot) { Parent = tag };

        var footerStart = grid.Rows.Count - grid.FooterRows;
        var rowTags = grid.Rows
            .Select((row, r) => new StructureTag(row.Path, row.Path, StructureRole.TR)
            {
                Parent = r < grid.HeaderRows ? head : r < footerStart ? body : foot,
            })
            .ToArray();
        var headerIds = HeaderIds(grid);
        var x = new double[columns.Length];
        for (var i = 1; i < columns.Length; i++)
        {
            x[i] = x[i - 1] + columns[i - 1];
        }

        var rows = MeasuredTableRow.Arrange([.. grid.Rows.Select((row, r) => new MeasuredTableRow
        {
            Path = row.Path,
            Tag = rowTags[r],
            MinimumHeight = padding.Vertical,
            Cells =
            [
                .. row.Cells.Select(cell => new MeasuredTableCell(
                    x[cell.Column], Cell(table, grid, r, cell, rowTags[r], columns, path, padding, headerIds, maxHeight, depth))
                {
                    RowSpan = cell.RowSpan,
                    Border = CellBorder(cell),
                }),
            ],
        })]);

        var caption = Caption(table, path, tag, tableWidth, width);
        var style = table.Style;

        // A repeated footer is on every part; otherwise its rows follow the body like any other.
        var repeatFooter = table.RepeatFooterRows;
        var groups = Groups(grid, rows, grid.HeaderRows, footerStart);
        if (!repeatFooter)
        {
            groups.AddRange(Groups(grid, rows, footerStart, rows.Length));
        }

        var blockWidth = Math.Max(tableWidth, caption?.Width ?? 0);
        return new MeasuredTable
        {
            Path = path,
            Kind = "table",
            Width = blockWidth,
            TableWidth = tableWidth,
            Overflow = blockWidth > width + MeasuredBlock.Tolerance,
            Tag = tag,
            Caption = caption,
            Header = rows[..grid.HeaderRows],
            Body = groups,
            Footer = repeatFooter ? rows[footerStart..] : [],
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
        if (table.Caption is { } caption)
        {
            var (captionLeast, captionMost) = new ContentWidths(measurer).Of([caption], path + "/caption", depth + 1);
            (least, most) = (Math.Max(least, captionLeast), Math.Max(most, captionMost));
        }

        return (least, most);
    }

    // The rows of a row span are one group and are never separated.
    private static List<IReadOnlyList<MeasuredTableRow>> Groups(TableGrid grid, MeasuredTableRow[] rows, int from, int to)
    {
        var groups = new List<IReadOnlyList<MeasuredTableRow>>();
        var start = from;
        var end = from;
        for (var r = from; r < to; r++)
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

    private static CosDictionary? Summary(Table table) => string.IsNullOrWhiteSpace(table.Summary)
        ? null
        : new CosDictionary { ["O"] = new CosName("Table"), ["Summary"] = CosString.FromText(table.Summary) };

    // The names that cells of this table can refer to.
    private static HashSet<string> HeaderIds(TableGrid grid) => grid.Rows
        .SelectMany(static r => r.Cells)
        .Select(static c => c.Cell?.HeaderId)
        .OfType<string>()
        .Where(static id => id.Length > 0)
        .ToHashSet(StringComparer.Ordinal);

    private MeasuredText? Caption(Table table, string path, StructureTag tag, double tableWidth, double width)
    {
        if (table.Caption is not { } caption)
        {
            return null;
        }

        var captionPath = path + "/caption";
        var style = measurer.ParagraphStyle(caption, captionPath);
        var spans = measurer.Spans(caption.Inlines, captionPath + "/inlines", style);
        var natural = spans.Count == 0 ? 0 : measurer.Wrapper(spans).Widths().Maximum;

        // A narrow table does not squeeze its title.
        var captionWidth = Math.Max(tableWidth, Math.Min(natural + Slack, width));
        var maxLines = measurer.LineLimit(caption, captionPath);
        return measurer.Wrapped("caption", StructureRole.Caption, spans, style, captionPath, captionWidth, maxLines) with
        {
            Tag = new StructureTag(captionPath, captionPath, StructureRole.Caption) { Parent = tag },
        };
    }

    private Border? CellBorder(TableGridCell cell) => cell.Cell?.Border is { } border
        ? border with { Width = Length.Pt(measurer.Size(border.Width, cell.Path + "/border/width")) }
        : null;

    // The header cells this cell names, without those its table does not have.
    private CosArray? Headers(TableGridCell cell, HashSet<string> headerIds)
    {
        var names = new CosArray();
        for (var i = 0; i < (cell.Cell?.Headers?.Count ?? 0); i++)
        {
            if (cell.Cell!.Headers![i] is { } name && headerIds.Contains(name))
            {
                names.Add(CosString.FromText(name));
            }
            else
            {
                diagnostics.Error(
                    "SPDF-LAY-008", string.Create(CultureInfo.InvariantCulture, $"{cell.Path}/headers/{i}"),
                    "No cell of the table has this header id.", "Use the headerId of a cell in this table.", "LAY-003/R1");
            }
        }

        return names.Count > 0 ? names : null;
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
        HashSet<string> headerIds,
        double maxHeight,
        int depth)
    {
        var header = row < grid.HeaderRows;
        var footer = row >= grid.Rows.Count - grid.FooterRows;
        var rowHeader = !header && cell.Column < grid.HeaderColumns;
        var headerId = string.IsNullOrEmpty(cell.Cell?.HeaderId) ? null : cell.Cell.HeaderId;
        var width = columns.Skip(cell.Column).Take(cell.ColumnSpan).Sum();
        var background = cell.Cell?.Background
            ?? grid.Rows[row].Row.Background
            ?? (header ? table.Style?.HeaderBackground
                : !footer && (row - grid.HeaderRows) % 2 == 1 ? table.Style?.AlternateRowBackground
                : null);

        // An empty cell in a header position is not a header of anything.
        var isHeader = (header || rowHeader || headerId is not null) && cell.Cell is not null;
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

        if (Headers(cell, headerIds) is { } names)
        {
            attributes["Headers"] = names;
        }

        // A second use of a name is reported and has no identifier.
        if (headerId is not null && measurer.Ids.HeaderCells.TryGetValue(headerId, out var owner) && owner != cell.Path)
        {
            headerId = null;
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
            VerticalAlign = cell.Cell?.VerticalAlign ?? VerticalAlign.Top,
            Overflow = width - padding.Horizontal < 0,
            Decoration = background is null ? BoxDecoration.None : BoxDecoration.None with { Background = background },
            Tag = new StructureTag(key, cell.Path, isHeader ? StructureRole.TH : StructureRole.TD)
            {
                Parent = rowTag,
                Attributes = attributes.Count > 1 ? attributes : null,
                Id = headerId,
            },
            Children = content,
        };
    }
}
