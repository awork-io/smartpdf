namespace SmartPdf.Core.Layout;

/// <summary>A box, row, column or spacer with its decoration and content.</summary>
internal sealed record BoxFragment : Fragment
{
    internal BoxDecoration Decoration { get; init; } = BoxDecoration.None;

    internal IReadOnlyList<Fragment> Children { get; init; } = [];
}
