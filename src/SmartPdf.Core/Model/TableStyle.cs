namespace SmartPdf.Core.Model;

/// <summary>
/// The look of a <see cref="Table"/>. <see langword="null"/> means not set.
/// </summary>
public sealed record TableStyle
{
    /// <summary>Space around the content of every cell; 4 pt above and below and 6 pt left and right if not set.</summary>
    public Edges? CellPadding { get; init; }

    /// <summary>Line around the table.</summary>
    public Border? Border { get; init; }

    /// <summary>Lines between rows.</summary>
    public Border? RowBorder { get; init; }

    /// <summary>Lines between columns.</summary>
    public Border? ColumnBorder { get; init; }

    /// <summary>Background of the header rows.</summary>
    public Color? HeaderBackground { get; init; }

    /// <summary>Background of every second row below the header.</summary>
    public Color? AlternateRowBackground { get; init; }

    /// <summary>Text style of all cells.</summary>
    public TextStyle? Text { get; init; }

    /// <summary>Text style of the header rows.</summary>
    public TextStyle? HeaderText { get; init; }
}
