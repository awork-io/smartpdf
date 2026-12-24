namespace SmartPdf.Core.Document;

/// <summary>A check box (<c>/FT /Btn</c>) with the states <c>Yes</c> and <c>Off</c>.</summary>
/// <param name="Element">The <c>/Form</c> structure element that owns the widget.</param>
internal sealed record CheckBoxWidget(StructureElement Element) : FormWidget(Element)
{
    /// <summary>Gets a value indicating whether the box is checked.</summary>
    internal bool Checked { get; init; }
}
