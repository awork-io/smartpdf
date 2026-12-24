namespace SmartPdf.Core.Layout;

/// <summary>A row of a measured table.</summary>
internal sealed record MeasuredTableRow
{
    internal required string Path { get; init; }

    internal required StructureTag Tag { get; init; }

    internal required double Height { get; init; }

    internal required IReadOnlyList<MeasuredTableCell> Cells { get; init; }
}
