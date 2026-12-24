using SmartPdf.Core.Content;
using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Document;

/// <summary>
/// A field that shows text in a font: a text field or a dropdown.
/// </summary>
/// <param name="Element">The <c>/Form</c> structure element that owns the widget.</param>
internal abstract record VariableTextWidget(StructureElement Element) : FormWidget(Element)
{
    /// <summary>Gets the font of the value and of what a reader types.</summary>
    internal required TrueTypeFont Font { get; init; }

    /// <summary>Gets the font size in points.</summary>
    internal required double FontSize { get; init; }

    /// <summary>Gets the text color.</summary>
    internal required ContentColor Color { get; init; }

    /// <summary>Gets the alignment as <c>/Q</c> writes it: 0 left, 1 centred, 2 right.</summary>
    internal int Quadding { get; init; }

    /// <summary>Gets the text of the appearance, relative to the lower left corner of the widget.</summary>
    internal IReadOnlyList<AppearanceText> Text { get; init; } = [];
}
