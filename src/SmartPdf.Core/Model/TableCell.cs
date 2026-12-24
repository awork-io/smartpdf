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
