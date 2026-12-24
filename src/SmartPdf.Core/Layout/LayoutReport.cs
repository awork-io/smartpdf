using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Where every node ended up, so that a layout can be checked without reading the PDF.</summary>
public sealed record LayoutReport
{
    /// <summary>The pages in order.</summary>
    public NodeList<LayoutPage> Pages { get; init; } = [];
}
