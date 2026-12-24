using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A cell of a measured row.</summary>
/// <param name="X">Distance from the left edge of the table.</param>
/// <param name="Content">The cell, as tall as the rows it covers.</param>
internal sealed record MeasuredTableCell(double X, MeasuredStack Content)
{
    /// <summary>How many rows the cell covers.</summary>
    internal int RowSpan { get; init; } = 1;

    /// <summary>The cell's own line, in place of the table's lines.</summary>
    internal Border? Border { get; init; }
}
