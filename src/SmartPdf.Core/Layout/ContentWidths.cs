using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>
/// The narrowest width content can take without splitting a word, and the width it takes without wrapping. Problems
/// with the content are reported when it is measured.
/// </summary>
internal sealed class ContentWidths(BlockMeasurer measurer)
{
    internal (double Minimum, double Maximum) Of(NodeList<BlockNode>? nodes, string path, int depth)
    {
        var (minimum, maximum) = (0.0, 0.0);
        for (var i = 0; i < (nodes?.Count ?? 0); i++)
        {
            var (least, most) = Of(nodes![i], FormattableString.Invariant($"{path}/{i}"), depth);
            (minimum, maximum) = (Math.Max(minimum, least), Math.Max(maximum, most));
        }

        return (minimum, maximum);
    }

    private static double Points(Length? length) =>
        length is { Points: >= 0 and <= BlockMeasurer.Limit } value ? value.Points : 0;

    private static double Horizontal(Edges? edges) => Points(edges?.Left) + Points(edges?.Right);

    internal (double Minimum, double Maximum) Of(BlockNode? node, string path, int depth)
    {
        if (node is null || depth > BlockMeasurer.MaximumDepth)
        {
            return (0, 0);
        }

        switch (node)
        {
            case Heading heading:
                return Text(heading.Inlines, measurer.HeadingStyle(heading, Math.Clamp(heading.Level, 1, 6), path), path);
            case Paragraph paragraph:
                return Text(paragraph.Inlines, measurer.ParagraphStyle(paragraph, path), path);
            case Column column:
                return Of(column.Children, path + "/children", depth + 1);
            case Row row:
                return Row(row, path, depth);
            case LayerStack stack:
                return Of(stack.Primary, path + "/primary", depth + 1);
            case Positioned positioned when !measurer.TakesNoSpace(positioned):
                return Of(positioned.Child, path + "/child", depth + 1);
            case Box { Style: { Width: { } width } style }:
                var total = Points(width) + Horizontal(style.Margin);
                return (total, total);
            case Box box:
                var around = Horizontal(box.Style?.Padding) + Horizontal(box.Style?.Margin) + (2 * Points(box.Style?.Border?.Width));
                var (least, most) = Of(box.Children, path + "/children", depth + 1);
                return (least + around, most + around);
            case Image image:
                var size = measurer.ImageWidth(image);
                return (image.Width is null ? 0 : size, size);
            case Table table:
                return new TableMeasurer(measurer, measurer.Diagnostics).Widths(table, path, depth + 1);
            case List list:
                return new ListMeasurer(measurer, measurer.Diagnostics).Widths(list, path, depth + 1);
            case TextField or CheckBox or Dropdown:
                return new FieldMeasurer(measurer, measurer.Diagnostics).Widths(node, path);
            default:
                return (0, 0);
        }
    }

    // Children with a width keep it; the others share the rest equally, so each needs as much as the widest one.
    private (double Minimum, double Maximum) Row(Row row, string path, int depth)
    {
        var (fixedWidth, minimum, maximum, flexible, columns) = (0.0, 0.0, 0.0, 0, 0);
        var children = row.Children ?? [];
        for (var i = 0; i < children.Count; i++)
        {
            var childPath = FormattableString.Invariant($"{path}/children/{i}");
            if (measurer.TakesNoSpace(children[i]))
            {
                continue;
            }

            columns++;
            switch (children[i])
            {
                case Spacer spacer:
                    fixedWidth += Points(spacer.Size);
                    break;
                case Box { Style.Width: not null } or Image { Width: not null } or TextField { Width: not null } or Dropdown { Width: not null }:
                    fixedWidth += Of(children[i], childPath, depth + 1).Maximum;
                    break;
                default:
                    var (least, most) = Of(children[i], childPath, depth + 1);
                    (minimum, maximum, flexible) = (Math.Max(minimum, least), Math.Max(maximum, most), flexible + 1);
                    break;
            }
        }

        fixedWidth += Points(row.Gap) * Math.Max(0, columns - 1);
        return (fixedWidth + (minimum * flexible), fixedWidth + (maximum * flexible));
    }

    private (double Minimum, double Maximum) Text(NodeList<InlineNode>? inlines, ResolvedStyle style, string path)
    {
        var spans = measurer.Spans(inlines, path + "/inlines", style);
        return spans.Count == 0 ? (0, 0) : measurer.Wrapper(spans).Widths();
    }
}
