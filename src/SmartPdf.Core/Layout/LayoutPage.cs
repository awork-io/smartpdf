using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>One page of the layout.</summary>
public sealed record LayoutPage
{
    /// <summary>Page number, starting at 1.</summary>
    public required int Number { get; init; }

    /// <summary>Index of the section in the document.</summary>
    public required int SectionIndex { get; init; }

    /// <summary>Page width in points.</summary>
    public required double Width { get; init; }

    /// <summary>Page height in points.</summary>
    public required double Height { get; init; }

    /// <summary>Background, header, body, footer and foreground boxes; containers come before their children.</summary>
    public NodeList<LayoutBox> Boxes { get; init; } = [];
}
