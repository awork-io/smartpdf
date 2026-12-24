using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Finds the widths of table columns.</summary>
internal static class ColumnSizing
{
    /// <param name="columns">The column definitions.</param>
    /// <param name="minimum">For each column the width of its longest word, padding included.</param>
    /// <param name="maximum">For each column the width of its widest unwrapped content.</param>
    /// <param name="available">The width of the table's area.</param>
    /// <returns>The widths. Their sum is larger than <paramref name="available"/> if the content cannot fit.</returns>
    internal static double[] Widths(
        IReadOnlyList<TableTrack> columns,
        IReadOnlyList<double> minimum,
        IReadOnlyList<double> maximum,
        double available)
    {
        var widths = new double[columns.Count];
        var all = Enumerable.Range(0, columns.Count).ToArray();
        var automatic = all.Where(i => columns[i].Kind == TableTrackKind.Auto).ToArray();
        var shared = all.Where(i => columns[i].Kind == TableTrackKind.Fraction).ToList();
        var remaining = available;
        foreach (var i in all.Where(i => columns[i].Kind == TableTrackKind.Fixed))
        {
            widths[i] = columns[i].Value;
            remaining -= widths[i];
        }

        // Content columns get what they ask for, but leave every shared column its longest word.
        var room = remaining - shared.Sum(i => minimum[i]);
        var (least, most) = (automatic.Sum(i => minimum[i]), automatic.Sum(i => maximum[i]));
        var part = most <= room ? 1 : least >= room ? 0 : (room - least) / (most - least);
        foreach (var i in automatic)
        {
            widths[i] = minimum[i] + ((maximum[i] - minimum[i]) * part);
            remaining -= widths[i];
        }

        // Shared columns split the rest by weight; one that would be narrower than its longest word keeps that width.
        remaining = Math.Max(0, remaining);
        while (shared.Count > 0)
        {
            var weight = shared.Sum(i => columns[i].Value);
            var unit = weight > 0 ? remaining / weight : 0;
            var narrow = shared.Where(i => minimum[i] > (unit * columns[i].Value) + MeasuredBlock.Tolerance).ToArray();
            if (narrow.Length == 0)
            {
                foreach (var i in shared)
                {
                    widths[i] = unit * columns[i].Value;
                }

                break;
            }

            foreach (var i in narrow)
            {
                widths[i] = minimum[i];
                remaining = Math.Max(0, remaining - minimum[i]);
                shared.Remove(i);
            }
        }

        return widths;
    }
}
