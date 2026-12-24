namespace SmartPdf.Core.Model;

/// <summary>
/// Puts the content that follows it in the section on a new page. It paints nothing. One at the start or the end
/// of a section, or next to another, adds no page. It is ignored in a header or a footer and as a row column,
/// and like <see cref="BlockNode.BreakBefore"/> it does not split a list item or a box with a fixed height, such
/// as a table cell, that fits the page.
/// </summary>
public sealed record PageBreak : BlockNode;
