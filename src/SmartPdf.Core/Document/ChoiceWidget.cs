namespace SmartPdf.Core.Document;

/// <summary>A dropdown (<c>/FT /Ch</c> with the combo flag).</summary>
/// <param name="Element">The <c>/Form</c> structure element that owns the widget.</param>
internal sealed record ChoiceWidget(StructureElement Element) : VariableTextWidget(Element)
{
    /// <summary>Gets the values to pick from.</summary>
    internal IReadOnlyList<string> Options { get; init; } = [];

    /// <summary>Gets the picked value.</summary>
    internal string? Selected { get; init; }
}
