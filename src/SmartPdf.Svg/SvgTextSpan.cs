namespace SmartPdf.Svg;

/// <summary>
/// Characters of one <c>text</c> or <c>tspan</c> element that share a style. Where they end up depends on the font,
/// so they are placed when the graphic is written.
/// </summary>
public sealed record SvgTextSpan
{
    internal SvgTextSpan(
        string text,
        double? x,
        double? y,
        double dx,
        double dy,
        double fontSize,
        bool bold,
        bool italic,
        SvgTextAnchor anchor,
        SvgFill? fill)
    {
        Text = text;
        X = x;
        Y = y;
        Dx = dx;
        Dy = dy;
        FontSize = fontSize;
        Bold = bold;
        Italic = italic;
        Anchor = anchor;
        Fill = fill;
    }

    /// <summary>Gets the characters, with white space already handled.</summary>
    public string Text { get; internal init; }

    /// <summary>Gets the absolute horizontal position that starts here, or <see langword="null"/> to go on.</summary>
    public double? X { get; }

    /// <summary>Gets the absolute baseline that starts here, or <see langword="null"/> to stay.</summary>
    public double? Y { get; }

    /// <summary>Gets the horizontal shift before the first character.</summary>
    public double Dx { get; }

    /// <summary>Gets the vertical shift before the first character.</summary>
    public double Dy { get; }

    /// <summary>Gets the font size, in element coordinates.</summary>
    public double FontSize { get; }

    /// <summary>Gets a value indicating whether the bold font is used.</summary>
    public bool Bold { get; }

    /// <summary>Gets a value indicating whether the italic font is used.</summary>
    public bool Italic { get; }

    /// <summary>Gets the <c>text-anchor</c>. It counts where an absolute position starts.</summary>
    public SvgTextAnchor Anchor { get; }

    /// <summary>Gets the paint, or <see langword="null"/> for characters that only take up room.</summary>
    public SvgFill? Fill { get; }
}
