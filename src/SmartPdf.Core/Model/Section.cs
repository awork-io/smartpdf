namespace SmartPdf.Core.Model;

/// <summary>
/// A sequence of pages with one page setup, header and footer.
/// </summary>
public sealed record Section
{
    /// <summary>Page size and margins.</summary>
    public PageSetup Page { get; init => field = value ?? new PageSetup(); } = new();

    /// <summary>Content repeated at the top of every page.</summary>
    public BlockNode? Header { get; init; }

    /// <summary>Content repeated at the bottom of every page.</summary>
    public BlockNode? Footer { get; init; }

    /// <summary>
    /// Painted on every page behind everything else. It covers the whole physical page, without the margins, and is
    /// decoration: screen readers do not read it.
    /// </summary>
    public BlockNode? Background { get; init; }

    /// <summary>Like <see cref="Background"/>, but painted on top of everything else.</summary>
    public BlockNode? Foreground { get; init; }

    /// <summary>Blocks that flow across the pages.</summary>
    public NodeList<BlockNode> Content { get; init => field = value ?? []; } = [];
}
