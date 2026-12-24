namespace SmartPdf.Core.Layout;

/// <summary>One finished page.</summary>
internal sealed record PageFragment
{
    internal required int SectionIndex { get; init; }

    internal required double Width { get; init; }

    internal required double Height { get; init; }

    internal required IReadOnlyList<Fragment> Header { get; init; }

    internal required IReadOnlyList<Fragment> Body { get; init; }

    internal required IReadOnlyList<Fragment> Footer { get; init; }

    /// <summary>The section's full-page layer behind everything else.</summary>
    internal IReadOnlyList<Fragment> Background { get; init; } = [];

    /// <summary>The section's full-page layer on top of everything else.</summary>
    internal IReadOnlyList<Fragment> Foreground { get; init; } = [];
}
