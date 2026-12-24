using System.Globalization;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>
/// The identifiers in the content of all sections, found before layout so that a link can lead forward. Each belongs
/// to the first node that uses it.
/// </summary>
internal sealed class DocumentIds
{
    private readonly DiagnosticBag _diagnostics;

    private DocumentIds(DiagnosticBag diagnostics) => _diagnostics = diagnostics;

    /// <summary>The path of the block with each <see cref="BlockNode.Id"/>.</summary>
    internal Dictionary<string, string> Blocks { get; } = new(StringComparer.Ordinal);

    /// <summary>The path of the cell with each <see cref="TableCell.HeaderId"/>.</summary>
    internal Dictionary<string, string> HeaderCells { get; } = new(StringComparer.Ordinal);

    internal static DocumentIds Collect(PdfDocument document, DiagnosticBag diagnostics)
    {
        var ids = new DocumentIds(diagnostics);
        for (var s = 0; s < document.Sections.Count; s++)
        {
            ids.Visit(document.Sections[s]?.Content, string.Create(CultureInfo.InvariantCulture, $"/sections/{s}/content"), depth: 0);
        }

        return ids;
    }

    private void Visit(NodeList<BlockNode>? nodes, string path, int depth)
    {
        for (var i = 0; i < (nodes?.Count ?? 0); i++)
        {
            Visit(nodes![i], string.Create(CultureInfo.InvariantCulture, $"{path}/{i}"), depth);
        }
    }

    // The paths and the depth limit are those of the layout.
    private void Visit(BlockNode? node, string path, int depth)
    {
        if (node is null or PageBreak || depth > BlockMeasurer.MaximumDepth)
        {
            return;
        }

        Add(Blocks, node.Id, path, path + "/id", "SPDF-LNK-002", "LAY-003/R3");
        switch (node)
        {
            case Box box:
                Visit(box.Children, path + "/children", depth + 1);
                break;
            case Column column:
                Visit(column.Children, path + "/children", depth + 1);
                break;
            case Row row:
                Visit(row.Children, path + "/children", depth + 1);
                break;
            case LayerStack stack:
                Visit(stack.Background, path + "/background", depth + 1);
                Visit(stack.Primary, path + "/primary", depth + 1);
                Visit(stack.Foreground, path + "/foreground", depth + 1);
                break;
            case Positioned positioned:
                Visit(positioned.Child, path + "/child", depth + 1);
                break;
            case List list:
                for (var i = 0; i < (list.Items?.Count ?? 0); i++)
                {
                    Visit(list.Items![i]?.Content, string.Create(CultureInfo.InvariantCulture, $"{path}/items/{i}/content"), depth + 1);
                }

                break;
            case Table table:
                Visit(table.Caption, path + "/caption", depth + 1);
                VisitRows(table, path, depth);
                break;
        }
    }

    private void VisitRows(Table table, string path, int depth)
    {
        for (var r = 0; r < (table.Rows?.Count ?? 0); r++)
        {
            var cells = table.Rows![r]?.Cells;
            for (var c = 0; c < (cells?.Count ?? 0); c++)
            {
                var cellPath = string.Create(CultureInfo.InvariantCulture, $"{path}/rows/{r}/cells/{c}");
                Add(HeaderCells, cells![c]?.HeaderId, cellPath, cellPath + "/headerId", "SPDF-LAY-008", "LAY-003/R1");
                Visit(cells[c]?.Content, cellPath + "/content", depth + 1);
            }
        }
    }

    private void Add(Dictionary<string, string> ids, string? id, string owner, string path, string code, string requirement)
    {
        if (!string.IsNullOrEmpty(id) && !ids.TryAdd(id, owner))
        {
            _diagnostics.Error(code, path, $"'{id}' is used twice; the first use keeps it.", "Give every node its own name.", requirement);
        }
    }
}
