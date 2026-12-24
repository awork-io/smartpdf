using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Layout;

/// <summary>The text of one inline node, ready to be wrapped.</summary>
/// <param name="Text">The text.</param>
/// <param name="Font">The resolved font.</param>
/// <param name="Style">The resolved style.</param>
/// <param name="Path">JSON Pointer to the inline node.</param>
/// <param name="Owners">JSON Pointers of the enclosing strong and emphasis nodes, outermost first.</param>
/// <param name="IsPageNumber">Whether the text is a page number, which depends on where the line ends up.</param>
internal sealed record InlineSpan(
    string Text,
    TrueTypeFont Font,
    ResolvedStyle Style,
    string Path,
    IReadOnlyList<string> Owners,
    bool IsPageNumber);
