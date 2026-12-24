using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A table of rows and cells. Rows are never split across pages.
/// </summary>
/// <param name="Rows">The rows from top to bottom, header rows first.</param>
public sealed record Table(NodeList<TableRow> Rows) : BlockNode
{
    /// <summary>The column widths. Empty means equal shares for as many columns as the widest row needs.</summary>
    public NodeList<TableTrack> Columns { get; init => field = value ?? []; } = [];

    /// <summary>How many rows at the top are headers. They repeat on every continued page.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HeaderRows { get; init; }

    /// <summary>How many columns at the left name their row.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HeaderColumns { get; init; }

    /// <summary>Padding, lines, backgrounds and text styles.</summary>
    public TableStyle? Style { get; init; }
}
