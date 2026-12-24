namespace SmartPdf.Core.Document;

/// <summary>A text field (<c>/FT /Tx</c>).</summary>
/// <param name="Element">The <c>/Form</c> structure element that owns the widget.</param>
internal sealed record TextWidget(StructureElement Element) : VariableTextWidget(Element)
{
    /// <summary>Gets the value, with lines separated by <c>\r</c>.</summary>
    internal string? Value { get; init; }

    /// <summary>Gets a value indicating whether the value has lines.</summary>
    internal bool Multiline { get; init; }

    /// <summary>Gets the most characters a reader may type.</summary>
    internal int? MaxLength { get; init; }
}
