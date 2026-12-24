namespace SmartPdf.Core.Model;

/// <summary>
/// Horizontal alignment of text lines, relative to the writing direction.
/// </summary>
public enum TextAlign
{
    /// <summary>Align to the start of the line (left for left-to-right text).</summary>
    Start,

    /// <summary>Center each line.</summary>
    Center,

    /// <summary>Align to the end of the line (right for left-to-right text).</summary>
    End,

    /// <summary>Stretch lines to the full width.</summary>
    Justify,
}
