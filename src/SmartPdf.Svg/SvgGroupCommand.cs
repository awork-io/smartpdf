using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>
/// Commands that are painted together first and then made translucent as a whole, so that overlapping shapes
/// inside the group do not show through each other.
/// </summary>
public sealed record SvgGroupCommand : SvgCommand
{
    internal SvgGroupCommand(string source, double opacity, NodeList<SvgCommand> commands)
        : base(source)
    {
        Opacity = opacity;
        Commands = commands;
    }

    /// <summary>Gets the opacity of the group, above 0 and below 1.</summary>
    public double Opacity { get; }

    /// <summary>Gets what the group paints, back to front.</summary>
    public NodeList<SvgCommand> Commands { get; }
}
