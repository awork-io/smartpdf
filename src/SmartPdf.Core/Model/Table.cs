using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A table of rows and cells. A row is split across pages only if it does not fit on a page of its own.
/// </summary>
/// <param name="Rows">The rows from top to bottom, header rows first and footer rows last.</param>
public sealed record Table(NodeList<TableRow> Rows) : BlockNode
{
    /// <summary>The column widths. Empty means equal shares for as many columns as the widest row needs.</summary>
    public NodeList<TableTrack> Columns { get; init => field = value ?? []; } = [];

    /// <summary>How many rows at the top are headers. They repeat on every continued page.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HeaderRows { get; init; }

    /// <summary>How many rows at the bottom are footers, such as totals.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int FooterRows { get; init; }

    /// <summary>Whether the footer rows are also at the bottom of every page before the last one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RepeatFooterRows { get; init; }

    /// <summary>The title above the table. A string is a paragraph of plain text.</summary>
    public Paragraph? Caption { get; init; }

    /// <summary>Describes the layout of the table for screen readers. It is not shown.</summary>
    public string? Summary { get; init; }

    /// <summary>How many columns at the left name their row.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HeaderColumns { get; init; }

    /// <summary>Padding, lines, backgrounds and text styles.</summary>
    public TableStyle? Style { get; init; }
}
