using SmartPdf.Core.Content;

namespace SmartPdf.Core.Document;

/// <summary>
/// The content of a widget's normal appearance.
/// </summary>
/// <param name="Normal">What the field shows; the checked state of a check box.</param>
/// <param name="Off">The unchecked state of a check box, or <c>null</c>.</param>
internal sealed record WidgetAppearance(ContentStreamBuilder Normal, ContentStreamBuilder? Off);
