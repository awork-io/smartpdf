using System.Globalization;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Turns a list into rows of a marker and a body.</summary>
internal sealed class ListMeasurer(BlockMeasurer measurer, DiagnosticBag diagnostics)
{
    private const double MarkerGap = 6;

    // Room for rounding, so that a marker never wraps.
    private const double Slack = 0.01;

    /// <summary>The list, or <see langword="null"/> if it has no items.</summary>
    internal MeasuredStack? List(List list, string path, double width, double maxHeight, int depth)
    {
        var items = Items(list, path);
        if (items.Count == 0)
        {
            return null;
        }

        var outer = measurer.Layers;
        measurer.Layers = [.. outer, new TextLayer(list.Style, path + "/style")];
        var markers = Markers(list, items, path);
        var column = MarkerWidth(list, markers, path);
        var bodyWidth = width - column - MarkerGap;
        var tag = new StructureTag(path, path, StructureRole.L)
        {
            Attributes = new CosDictionary
            {
                ["O"] = new CosName("List"),
                ["ListNumbering"] = new CosName(list.Ordered ? "Decimal" : measurer.ListDepth % 2 == 0 ? "Disc" : "None"),
            },
        };

        var rows = new List<MeasuredBlock>(items.Count);
        foreach (var ((item, itemPath), marker) in items.Zip(markers))
        {
            var label = measurer.Label(
                marker.Text, marker.Style with { Align = list.Ordered ? TextAlign.End : TextAlign.Start }, itemPath, column) with
            {
                Tag = new StructureTag(itemPath + "#label", itemPath, StructureRole.Lbl),
            };

            measurer.ListDepth++;
            var content = measurer.Blocks(item.Content, itemPath + "/content", Math.Max(0, bodyWidth), maxHeight, depth + 1);
            measurer.ListDepth--;

            var body = new MeasuredStack
            {
                Path = itemPath + "/content",
                Kind = "listBody",
                Width = Math.Max(0, bodyWidth),
                Tag = new StructureTag(itemPath + "#body", itemPath, StructureRole.LBody),
                Children = content,
            };
            rows.Add(new MeasuredRow
            {
                Path = itemPath,
                Kind = "listItem",
                Width = width,
                Gap = MarkerGap,
                Overflow = bodyWidth <= 0,
                Tag = new StructureTag(itemPath, itemPath, StructureRole.LI),
                Children = [label, body],
            });
        }

        measurer.Layers = outer;
        return new MeasuredStack
        {
            Path = path,
            Kind = "list",
            Width = width,
            Gap = measurer.Size(list.Gap, path + "/gap"),
            Tag = tag,
            Children = rows,
        };
    }

    /// <summary>The narrowest and the widest useful width of a list.</summary>
    internal (double Minimum, double Maximum) Widths(List list, string path, int depth)
    {
        var items = Items(list, path);
        if (items.Count == 0)
        {
            return (0, 0);
        }

        var outer = measurer.Layers;
        measurer.Layers = [.. outer, new TextLayer(list.Style, path + "/style")];
        var indent = MarkerWidth(list, Markers(list, items, path), path) + MarkerGap;
        var (minimum, maximum) = (0.0, 0.0);
        measurer.ListDepth++;
        foreach (var (item, itemPath) in items)
        {
            var (least, most) = new ContentWidths(measurer).Of(item.Content, itemPath + "/content", depth + 1);
            (minimum, maximum) = (Math.Max(minimum, least), Math.Max(maximum, most));
        }

        measurer.ListDepth--;
        measurer.Layers = outer;
        return (minimum + indent, maximum + indent);
    }

    private List<(ListItem Item, string Path)> Items(List list, string path)
    {
        var source = list.Items ?? [];
        var items = new List<(ListItem, string)>(source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            var itemPath = string.Create(CultureInfo.InvariantCulture, $"{path}/items/{i}");
            if (source[i] is { } item)
            {
                items.Add((item, itemPath));
            }
            else
            {
                diagnostics.Error("SPDF-LAY-006", itemPath, "A list item is missing.", "Remove the empty entry.");
            }
        }

        return items;
    }

    private List<(string Text, ResolvedStyle Style)> Markers(List list, List<(ListItem Item, string Path)> items, string path)
    {
        var start = list.Start ?? 1;
        if (list.Ordered && start is < 0 or > 1_000_000_000)
        {
            diagnostics.Error("SPDF-LAY-003", path + "/start", "The value cannot be used.", "Start at a number from 0.");
            start = 1;
        }

        var bullet = measurer.ListDepth % 2 == 0 ? "•" : "–";
        var style = measurer.ParagraphStyle(new Paragraph([]), path);
        return
        [
            .. items.Select((_, i) => (list.Ordered ? string.Create(CultureInfo.InvariantCulture, $"{start + i}.") : bullet, style)),
        ];
    }

    private double MarkerWidth(List list, List<(string Text, ResolvedStyle Style)> markers, string path)
    {
        var widest = markers.Select(m => measurer.LabelWidth(m.Text, m.Style, path)).Max() + Slack;
        return list.Indent is { } indent
            ? Math.Max(widest, measurer.Size(indent, path + "/indent") - MarkerGap)
            : widest;
    }
}
