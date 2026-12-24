namespace SmartPdf.Core.Layout;

/// <summary>One line of text.</summary>
/// <param name="Text">The visible text.</param>
/// <param name="Height">Line height in points.</param>
/// <param name="Spans">The shaped pieces from left to right.</param>
internal sealed record LineFragment(string Text, double Height, IReadOnlyList<SpanFragment> Spans);
