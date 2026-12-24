namespace SmartPdf.Svg;

/// <summary>
/// One entry of the display list: an <see cref="SvgPathCommand"/> or an <see cref="SvgGroupCommand"/>.
/// </summary>
public abstract record SvgCommand
{
    private protected SvgCommand(string source) => Source = source;

    /// <summary>Gets the element the command comes from, such as <c>/svg/g[1]/rect[2]</c>.</summary>
    public string Source { get; }
}
