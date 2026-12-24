namespace SmartPdf.Core.Model;

/// <summary>
/// A form field with a list of values to pick one from.
/// </summary>
/// <param name="Name">Field name, unique within the document and without periods.</param>
public sealed record Dropdown(string Name) : BlockNode
{
    /// <summary>Text painted above the field, and its name for screen readers. PDF/UA requires it.</summary>
    public string? Label { get; init; }

    /// <summary>The values to pick from. At least one, each different.</summary>
    public NodeList<string> Options { get; init => field = value ?? []; } = [];

    /// <summary>The picked value, one of <see cref="Options"/>.</summary>
    public string? Selected { get; init; }

    /// <summary>Width of the field; the available width if not set.</summary>
    public Length? Width { get; init; }

    /// <summary>Height of the field; one line if not set.</summary>
    public Length? Height { get; init; }

    /// <summary>Whether the reader cannot change the value.</summary>
    public bool ReadOnly { get; init; }
}
