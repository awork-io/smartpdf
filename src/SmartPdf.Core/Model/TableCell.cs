using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A cell of a <see cref="TableRow"/>.
/// </summary>
/// <param name="Content">The blocks in the cell.</param>
[method: JsonConstructor]
public sealed record TableCell(NodeList<BlockNode> Content)
{
    /// <summary>
    /// Creates a cell with one paragraph of plain text.
    /// </summary>
    /// <param name="text">The text.</param>
    public TableCell(string text)
        : this([new Paragraph(text)])
    {
    }

    /// <summary>How many columns the cell covers; one if not set.</summary>
    public int? ColSpan { get; init; }

    /// <summary>How many rows the cell covers; one if not set.</summary>
    public int? RowSpan { get; init; }

    /// <summary>
    /// Names a header cell, so that other cells can refer to it. It makes the cell a header and is unique in the
    /// document.
    /// </summary>
    public string? HeaderId { get; init; }

    /// <summary>
    /// The <see cref="HeaderId"/>s of the header cells that describe this cell, for tables that columns and rows
    /// alone do not explain.
    /// </summary>
    public NodeList<string>? Headers { get; init; }

    /// <summary>Where the content sits in the height of the cell; at the top if not set.</summary>
    public VerticalAlign? VerticalAlign { get; init; }

    /// <summary>A line around this cell in place of the table's lines; a width of zero removes them.</summary>
    public Border? Border { get; init; }

    /// <summary>Background of the cell.</summary>
    public Color? Background { get; init; }

    /// <summary>Text style of the cell.</summary>
    public TextStyle? Style { get; init; }

    /// <summary>
    /// Converts a string to a cell with one paragraph.
    /// </summary>
    /// <param name="text">The text.</param>
    public static implicit operator TableCell(string text) => new(text);
}
