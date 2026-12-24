namespace SmartPdf.Core.Layout;

/// <summary>A block with a known size, not yet on a page.</summary>
internal abstract record MeasuredBlock
{
    /// <summary>Slack for rounding when comparing lengths.</summary>
    internal const double Tolerance = 0.001;

    internal required string Path { get; init; }

    internal required string Kind { get; init; }

    /// <summary>Width including the margin.</summary>
    internal required double Width { get; init; }

    /// <summary>Height including the margin.</summary>
    internal abstract double Height { get; }

    internal bool KeepTogether { get; init; }

    internal bool KeepWithNext { get; init; }

    internal bool BreakBefore { get; init; }

    internal BreakReason Reason { get; init; }

    internal bool Overflow { get; init; }

    /// <summary>Whether the block, or its first content, asks for a new page.</summary>
    internal virtual bool BreaksBefore => BreakBefore;

    /// <summary>Whether the block ends with a page break, so that what follows it starts a new page.</summary>
    internal virtual bool BreaksAfter => false;

    /// <summary>Whether content after the first one asks for a new page.</summary>
    internal virtual bool HasBreakInside => false;

    // A heading is one unit even when the document does not say so.
    private bool KeepsLinesTogether => KeepTogether || Kind == "heading";

    /// <summary>Cuts the block so that the first part fits.</summary>
    /// <param name="available">The free height.</param>
    /// <param name="force">The page is still empty, so something must be placed.</param>
    internal MeasuredSplit Split(double available, bool force)
    {
        var fits = Height <= available + Tolerance;
        if (fits && (KeepsLinesTogether || !HasBreakInside))
        {
            return new MeasuredSplit(this, Rest: null);
        }

        if (KeepsLinesTogether && !force)
        {
            return new MeasuredSplit(First: null, this);
        }

        var split = SplitContent(available, force);
        return KeepsLinesTogether && split.First is { } first
            ? split with { First = first with { Overflow = true } }
            : split;
    }

    /// <summary>Creates the fragment with the block's top-left corner, margin included, at the given point.</summary>
    internal abstract Fragment Place(double x, double y);

    /// <summary>Cuts a block that does not fit as a whole. By default it cannot be cut.</summary>
    protected virtual MeasuredSplit SplitContent(double available, bool force) => force
        ? new MeasuredSplit(this with { Overflow = true }, Rest: null)
        : new MeasuredSplit(First: null, this);
}
