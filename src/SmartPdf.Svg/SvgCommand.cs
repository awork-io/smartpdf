namespace SmartPdf.Svg;

/// <summary>
/// One entry of the display list: an <see cref="SvgPathCommand"/>, an <see cref="SvgTextCommand"/> or an
/// <see cref="SvgGroupCommand"/>.
/// </summary>
public abstract record SvgCommand
{
    private protected SvgCommand(string source) => Source = source;

    /// <summary>Gets the element the command comes from, such as <c>/svg/g[1]/rect[2]</c>.</summary>
    public string Source { get; }

    /// <summary>Gets the area outside of which the command paints nothing, or <see langword="null"/>.</summary>
    public SvgClipPath? Clip { get; internal init; }
}
