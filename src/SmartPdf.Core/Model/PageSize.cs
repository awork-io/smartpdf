namespace SmartPdf.Core.Model;

/// <summary>
/// Width and height of a page.
/// </summary>
public sealed record PageSize
{
    /// <summary>Page width.</summary>
    public required Length Width { get; init; }

    /// <summary>Page height.</summary>
    public required Length Height { get; init; }

    /// <summary>Gets ISO A3 portrait.</summary>
    public static PageSize A3 { get; } = new() { Width = Length.Mm(297), Height = Length.Mm(420) };

    /// <summary>Gets ISO A4 portrait.</summary>
    public static PageSize A4 { get; } = new() { Width = Length.Mm(210), Height = Length.Mm(297) };

    /// <summary>Gets ISO A5 portrait.</summary>
    public static PageSize A5 { get; } = new() { Width = Length.Mm(148), Height = Length.Mm(210) };

    /// <summary>Gets US Letter portrait.</summary>
    public static PageSize Letter { get; } = new() { Width = Length.In(8.5), Height = Length.In(11) };

    /// <summary>Gets US Legal portrait.</summary>
    public static PageSize Legal { get; } = new() { Width = Length.In(8.5), Height = Length.In(14) };

    /// <summary>
    /// Returns this size with width and height swapped.
    /// </summary>
    public PageSize Landscape() => new() { Width = Height, Height = Width };
}
