using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A text style that the content of a table or list inherits.</summary>
/// <param name="Style">The style.</param>
/// <param name="Path">JSON Pointer to it.</param>
internal sealed record TextLayer(TextStyle? Style, string Path);
