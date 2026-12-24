using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>
/// An immutable vector display list. Coordinates are in CSS pixels, with the origin at the top left and y
/// pointing down.
/// </summary>
public sealed record SvgGraphic
{
    private const double PointsPerPixel = 0.75;

    internal SvgGraphic(double width, double height, NodeList<SvgCommand> commands, NodeList<Diagnostic> diagnostics)
    {
        Width = width;
        Height = height;
        Commands = commands;
        Diagnostics = diagnostics;
    }

    /// <summary>Gets the width of the viewport in CSS pixels; 0 when the document could not be read.</summary>
    public double Width { get; }

    /// <summary>Gets the height of the viewport in CSS pixels; 0 when the document could not be read.</summary>
    public double Height { get; }

    /// <summary>Gets the natural width in PDF points (1 CSS pixel is 0.75 points).</summary>
    public double WidthInPoints => Width * PointsPerPixel;

    /// <summary>Gets the natural height in PDF points.</summary>
    public double HeightInPoints => Height * PointsPerPixel;

    /// <summary>Gets what to paint, back to front.</summary>
    public NodeList<SvgCommand> Commands { get; }

    /// <summary>Gets the problems found, including everything that was dropped.</summary>
    public NodeList<Diagnostic> Diagnostics { get; }
}
