namespace SmartPdf.Core.Layout;

/// <summary>The finished layout of a document, before any PDF is written.</summary>
/// <param name="Pages">The pages in order.</param>
internal sealed record DocumentFragment(IReadOnlyList<PageFragment> Pages);
