namespace SmartPdf.Core.Layout;

/// <summary>A positioned piece of the document on one page.</summary>
internal abstract record Fragment
{
    internal required string NodePath { get; init; }

    internal required string Kind { get; init; }

    internal required LayoutRect Bounds { get; init; }

    internal BreakReason BreakReason { get; init; }

    internal bool Overflow { get; init; }
}
