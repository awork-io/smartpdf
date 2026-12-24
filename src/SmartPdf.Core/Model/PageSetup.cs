namespace SmartPdf.Core.Model;

/// <summary>
/// Page size and margins of a section.
/// </summary>
public sealed record PageSetup
{
    private static readonly Edges DefaultMargin = Edges.All(Length.Mm(20));

    /// <summary>Page size. A4 by default.</summary>
    public PageSize Size { get; init => field = value ?? PageSize.A4; } = PageSize.A4;

    /// <summary>Page margins. 20 mm on every side by default.</summary>
    public Edges Margin { get; init => field = value ?? DefaultMargin; } = DefaultMargin;
}
