using SmartPdf.Core.Document;

namespace SmartPdf.Core.Layout;

/// <summary>The lines of a heading or paragraph on one page.</summary>
internal sealed record TextFragment : Fragment
{
    internal required StructureRole Role { get; init; }

    internal required ResolvedStyle Style { get; init; }

    internal ResolvedFont? Font { get; init; }

    internal required IReadOnlyList<LineFragment> Lines { get; init; }

    internal StructureTag? Tag { get; init; }

    internal string? OutlineTitle { get; init; }
}
