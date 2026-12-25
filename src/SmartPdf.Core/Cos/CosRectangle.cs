namespace SmartPdf.Core.Cos;

/// <summary>
/// A page boundary rectangle in default user space units, normalized so that left &lt;= right and bottom &lt;= top.
/// </summary>
/// <param name="Left">Lower x coordinate.</param>
/// <param name="Bottom">Lower y coordinate.</param>
/// <param name="Right">Upper x coordinate.</param>
/// <param name="Top">Upper y coordinate.</param>
public readonly record struct CosRectangle(double Left, double Bottom, double Right, double Top)
{
    /// <summary>Gets the width.</summary>
    public double Width => Right - Left;

    /// <summary>Gets the height.</summary>
    public double Height => Top - Bottom;
}
