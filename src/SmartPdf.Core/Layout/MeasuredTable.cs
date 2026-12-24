using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>
/// A table. It can be cut between rows that no row span joins, and through rows that no page can hold. It repeats its
/// header rows, and its footer rows if asked to.
/// </summary>
internal sealed record MeasuredTable : MeasuredBlock
{
    internal required StructureTag Tag { get; init; }

    internal required double TableWidth { get; init; }

    /// <summary>The title above the first part.</summary>
    internal MeasuredText? Caption { get; init; }

    internal required IReadOnlyList<MeasuredTableRow> Header { get; init; }

    /// <summary>The rows below the header, grouped where row spans join them.</summary>
    internal required IReadOnlyList<IReadOnlyList<MeasuredTableRow>> Body { get; init; }

    /// <summary>The footer rows that are on every part.</summary>
    internal required IReadOnlyList<MeasuredTableRow> Footer { get; init; }

    /// <summary>Whether this part continues a table from the page before.</summary>
    internal bool Continued { get; init; }

    /// <summary>Whether another part follows, which repeats the footer.</summary>
    internal bool Continues { get; init; }

    internal Border? Border { get; init; }

    internal Border? RowBorder { get; init; }

    internal Border? ColumnBorder { get; init; }

    internal override double Height => (Caption?.Height ?? 0) + HeightOf(Header) + Body.Sum(HeightOf) + HeightOf(Footer);

    internal override Fragment Place(double x, double y)
    {
        var rows = new List<Fragment>();
        var cells = new List<(LayoutRect Bounds, Border? Border)>();
        if (Caption is not null)
        {
            rows.Add(Caption.Place(x, y));
        }

        var start = y + (Caption?.Height ?? 0);
        var top = start;
        foreach (var row in Header)
        {
            Add(row, repeated: Continued, taggedLater: false);
        }

        foreach (var row in Body.SelectMany(static g => g))
        {
            Add(row, repeated: false, taggedLater: false);
        }

        foreach (var row in Footer)
        {
            // The last part has the tagged footer.
            Add(row, repeated: Continues, taggedLater: Continues);
        }

        var area = new LayoutRect { X = x, Y = start, Width = TableWidth, Height = top - start };
        return new BoxFragment
        {
            NodePath = Path,
            Kind = Kind,
            Bounds = new LayoutRect { X = x, Y = y, Width = TableWidth, Height = Height },
            BreakReason = Reason,
            Overflow = Overflow,
            Tag = Tag,
            Children = rows,
            Rules = new TableRules(this, area, cells).Create(),
        };

        void Add(MeasuredTableRow row, bool repeated, bool taggedLater)
        {
            rows.Add(new BoxFragment
            {
                NodePath = row.Path,
                Kind = "tableRow",
                Bounds = new LayoutRect { X = x, Y = top, Width = TableWidth, Height = row.Height },
                Tag = row.Tag,
                Repeated = repeated,
                TaggedLater = taggedLater,
                Children = [.. row.Cells.Select(c => c.Content.Place(x + c.X, top))],
            });
            cells.AddRange(row.Cells.Select(c => (
                new LayoutRect { X = x + c.X, Y = top, Width = c.Content.Width, Height = c.Content.Height },
                c.Border)));
            top += row.Height;
        }
    }

    protected override MeasuredSplit SplitContent(double available, bool force)
    {
        var around = (Caption?.Height ?? 0) + HeightOf(Header) + HeightOf(Footer);
        var count = 0;
        var height = around;
        while (count < Body.Count && height + HeightOf(Body[count]) <= available + Tolerance)
        {
            height += HeightOf(Body[count++]);
        }

        IReadOnlyList<IReadOnlyList<MeasuredTableRow>> first = [.. Body.Take(count)];
        IReadOnlyList<IReadOnlyList<MeasuredTableRow>> rest = [.. Body.Skip(count)];
        var overflow = Overflow;
        if (count == 0)
        {
            if (!force || Body.Count == 0)
            {
                return base.SplitContent(available, force);
            }

            // Not even an empty page holds these rows.
            if (TableRowSplitter.Split(Body[0], available - around) is { } cut)
            {
                first = [cut.Above];
                rest = cut.Below.Length > 0 ? [cut.Below, .. Body.Skip(1)] : [.. Body.Skip(1)];
            }
            else
            {
                first = [Body[0]];
                rest = [.. Body.Skip(1)];
                overflow = true;
            }
        }

        var next = rest.Count == 0
            ? null
            : this with
            {
                Body = rest,
                Caption = null,
                Continued = true,
                Reason = BreakReason.Continued,
                BreakBefore = false,
                Overflow = false,
            };
        return new MeasuredSplit(this with { Body = first, Continues = next is not null, Overflow = overflow }, next);
    }

    private static double HeightOf(IReadOnlyList<MeasuredTableRow> rows) => rows.Sum(static r => r.Height);
}
