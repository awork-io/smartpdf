using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A cell at its place in the grid of a table.</summary>
/// <param name="Cell">The cell, or <see langword="null"/> for one that fills a gap.</param>
/// <param name="Path">JSON Pointer to the cell, or to the row for a filled gap.</param>
/// <param name="Column">First column.</param>
/// <param name="ColumnSpan">Number of columns.</param>
/// <param name="RowSpan">Number of rows.</param>
internal sealed record TableGridCell(TableCell? Cell, string Path, int Column, int ColumnSpan, int RowSpan);
