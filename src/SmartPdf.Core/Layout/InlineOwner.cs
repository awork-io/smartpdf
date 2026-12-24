using SmartPdf.Core.Document;

namespace SmartPdf.Core.Layout;

/// <summary>An inline node around a text, such as a strong or link node.</summary>
/// <param name="Path">JSON Pointer to the node.</param>
/// <param name="Role">Its structure type.</param>
internal sealed record InlineOwner(string Path, StructureRole Role);
