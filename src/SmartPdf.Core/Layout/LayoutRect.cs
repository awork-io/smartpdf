namespace SmartPdf.Core.Layout;

/// <summary>A rectangle on a page, in points. The origin is the top-left corner of the page.</summary>
public readonly record struct LayoutRect
{
    /// <summary>Distance from the left edge of the page.</summary>
    public double X { get; init; }

    /// <summary>Distance from the top edge of the page.</summary>
    public double Y { get; init; }

    /// <summary>Width.</summary>
    public double Width { get; init; }

    /// <summary>Height.</summary>
    public double Height { get; init; }
}
