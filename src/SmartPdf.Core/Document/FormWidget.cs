namespace SmartPdf.Core.Document;

/// <summary>
/// A form field with its one widget on a page (ISO 32000-1 §12.7). The rectangle is in PDF coordinates.
/// </summary>
/// <param name="Element">The <c>/Form</c> structure element that owns the widget.</param>
internal abstract record FormWidget(StructureElement Element) : PageAnnotation(Element)
{
    /// <summary>Gets the field name, unique in the document.</summary>
    internal required string Name { get; init; }

    /// <summary>Gets the JSON Pointer to the field's node, for diagnostics.</summary>
    internal required string Path { get; init; }

    /// <summary>Gets the left edge.</summary>
    internal required double X { get; init; }

    /// <summary>Gets the bottom edge.</summary>
    internal required double Y { get; init; }

    /// <summary>Gets the width.</summary>
    internal required double Width { get; init; }

    /// <summary>Gets the height.</summary>
    internal required double Height { get; init; }

    /// <summary>Gets the name shown to the reader.</summary>
    internal string? Tooltip { get; init; }

    /// <summary>Gets a value indicating whether the reader cannot change the value.</summary>
    internal bool ReadOnly { get; init; }

    /// <summary>Gets a value indicating whether the form asks for a value.</summary>
    internal bool Required { get; init; }

    /// <summary>Gets how the field looks, once it is on a page.</summary>
    internal WidgetAppearance? Appearance { get; init; }
}
