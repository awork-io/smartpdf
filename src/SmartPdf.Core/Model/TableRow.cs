namespace SmartPdf.Core.Model;

/// <summary>
/// A row of a <see cref="Table"/>.
/// </summary>
/// <param name="Cells">The cells from left to right. Columns covered by a row span from above are skipped.</param>
public sealed record TableRow(NodeList<TableCell> Cells)
{
    /// <summary>Background of the row.</summary>
    public Color? Background { get; init; }

    /// <summary>Text style of the cells in this row.</summary>
    public TextStyle? Style { get; init; }
}
