namespace SmartPdf.Core.Layout;

/// <summary>The finished layout of a document, before any PDF is written.</summary>
/// <param name="Pages">The pages in order.</param>
internal sealed record DocumentFragment(IReadOnlyList<PageFragment> Pages)
{
    /// <summary>Where the blocks with an identifier are, by identifier.</summary>
    internal IReadOnlyDictionary<string, LinkAnchor> Anchors { get; init; } = new Dictionary<string, LinkAnchor>();
}
