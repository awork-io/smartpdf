using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>
/// Commands that belong together. A translucent group is painted first and then made translucent as a whole, so
/// that overlapping shapes inside it do not show through each other. An opaque group only shares a clip path.
/// </summary>
public sealed record SvgGroupCommand : SvgCommand
{
    internal SvgGroupCommand(string source, double opacity, NodeList<SvgCommand> commands)
        : base(source)
    {
        Opacity = opacity;
        Commands = commands;
    }

    /// <summary>Gets the opacity of the group, above 0; 1 for a group that only clips.</summary>
    public double Opacity { get; }

    /// <summary>Gets what the group paints, back to front.</summary>
    public NodeList<SvgCommand> Commands { get; }
}
