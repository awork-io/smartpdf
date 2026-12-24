namespace SmartPdf.Core.Model;

/// <summary>
/// A form field that is checked or unchecked.
/// </summary>
/// <param name="Name">Field name, unique within the document and without periods.</param>
public sealed record CheckBox(string Name) : BlockNode
{
    /// <summary>Text painted right of the box, and its name for screen readers. PDF/UA requires it.</summary>
    public string? Label { get; init; }

    /// <summary>Whether the box is checked.</summary>
    public bool Checked { get; init; }

    /// <summary>Side length of the box; the font size if not set.</summary>
    public Length? Size { get; init; }

    /// <summary>Whether the reader cannot change the box.</summary>
    public bool ReadOnly { get; init; }
}
