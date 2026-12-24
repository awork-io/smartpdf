namespace SmartPdf.Core.Layout;

/// <summary>A box, row, column or spacer with its decoration and content.</summary>
internal sealed record BoxFragment : Fragment
{
    internal BoxDecoration Decoration { get; init; } = BoxDecoration.None;

    internal IReadOnlyList<Fragment> Children { get; init; } = [];

    internal StructureTag? Tag { get; init; }

    /// <summary>Degrees the box and its content are turned clockwise around its centre.</summary>
    internal double Rotation { get; init; }

    /// <summary>Whether this repeats content of an earlier page, which is then not tagged again.</summary>
    internal bool Repeated { get; init; }

    /// <summary>
    /// Whether a later page repeats this content and tags it there, so that its links belong to those tags.
    /// </summary>
    internal bool TaggedLater { get; init; }

    /// <summary>Lines painted over the children.</summary>
    internal IReadOnlyList<RuleLine> Rules { get; init; } = [];
}
