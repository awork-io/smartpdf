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
}
