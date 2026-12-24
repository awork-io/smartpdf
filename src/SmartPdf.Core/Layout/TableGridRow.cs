using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A row of the grid of a table.</summary>
/// <param name="Row">The row.</param>
/// <param name="Path">JSON Pointer to the row.</param>
/// <param name="Cells">The cells that start in this row, from left to right.</param>
internal sealed record TableGridRow(TableRow Row, string Path, IReadOnlyList<TableGridCell> Cells);
