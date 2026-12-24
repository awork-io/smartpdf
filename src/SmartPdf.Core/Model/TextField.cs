namespace SmartPdf.Core.Model;

/// <summary>
/// A form field that a reader can type into.
/// </summary>
/// <param name="Name">Field name, unique within the document and without periods.</param>
public sealed record TextField(string Name) : BlockNode
{
    /// <summary>Text painted above the field, and its name for screen readers. PDF/UA requires it.</summary>
    public string? Label { get; init; }

    /// <summary>The text in the field.</summary>
    public string? Value { get; init; }

    /// <summary>Gray text shown while the value is empty. It also prints until the field is filled.</summary>
    public string? Placeholder { get; init; }

    /// <summary>Width of the field; the available width if not set.</summary>
    public Length? Width { get; init; }

    /// <summary>Height of the field; one line, or four when <see cref="Multiline"/>, if not set.</summary>
    public Length? Height { get; init; }

    /// <summary>Whether the field holds several lines.</summary>
    public bool Multiline { get; init; }

    /// <summary>Whether the reader cannot change the value.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>Whether the form asks for a value.</summary>
    public bool Required { get; init; }

    /// <summary>The most characters the field holds.</summary>
    public int? MaxLength { get; init; }
}
