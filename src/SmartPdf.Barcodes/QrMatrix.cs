using SmartPdf.Core.Content;
using SmartPdf.Core.Model;

namespace SmartPdf.Barcodes;

/// <summary>The modules of one QR code. It does not change.</summary>
public sealed class QrMatrix
{
    private const double DefaultModuleSize = 2;
    private const int DefaultQuietZone = 4;

    private readonly bool[,] _modules;

    internal QrMatrix(int version, QrErrorCorrection errorCorrection, int mask, bool[,] modules)
    {
        Version = version;
        ErrorCorrection = errorCorrection;
        Mask = mask;
        _modules = modules;
    }

    /// <summary>Gets the version, 1 to 40.</summary>
    public int Version { get; }

    /// <summary>Gets the error correction level.</summary>
    public QrErrorCorrection ErrorCorrection { get; }

    /// <summary>Gets the mask pattern, 0 to 7.</summary>
    public int Mask { get; }

    /// <summary>Gets the number of modules of a side, without the quiet zone.</summary>
    public int Size => _modules.GetLength(0);

    /// <summary>Gets whether a module is dark.</summary>
    /// <param name="row">The row, counted from the top.</param>
    /// <param name="column">The column, counted from the left.</param>
    public bool this[int row, int column]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(row);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Size);
            ArgumentOutOfRangeException.ThrowIfNegative(column);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Size);
            return _modules[row, column];
        }
    }

    /// <summary>Returns the symbol as SVG markup, ready to be the resource of an <see cref="Image"/>.</summary>
    /// <param name="moduleSize">The size of a module in points.</param>
    /// <param name="quietZone">The light margin in modules. Scanners expect 4.</param>
    /// <param name="foreground">The colour of the dark modules; black when not set. It must be opaque.</param>
    /// <param name="background">The colour behind the symbol; white when not set. Alpha 0 paints nothing.</param>
    /// <returns>The markup.</returns>
    public string ToSvg(
        double moduleSize = DefaultModuleSize, int quietZone = DefaultQuietZone, Color? foreground = null, Color? background = null) =>
        Draw(moduleSize, quietZone, foreground, background).ToSvg();

    /// <summary>Returns the symbol as a vector graphic of one path.</summary>
    /// <param name="moduleSize">The size of a module in points.</param>
    /// <param name="quietZone">The light margin in modules. Scanners expect 4.</param>
    /// <param name="foreground">The colour of the dark modules; black when not set. It must be opaque.</param>
    /// <param name="background">The colour behind the symbol; white when not set. Alpha 0 paints nothing.</param>
    /// <returns>The graphic.</returns>
    public IVectorGraphic ToVectorGraphic(
        double moduleSize = DefaultModuleSize, int quietZone = DefaultQuietZone, Color? foreground = null, Color? background = null) =>
        Draw(moduleSize, quietZone, foreground, background);

    private ModuleDrawing Draw(double moduleSize, int quietZone, Color? foreground, Color? background)
    {
        ModuleDrawing.RequireLength(moduleSize, nameof(moduleSize));
        ArgumentOutOfRangeException.ThrowIfNegative(quietZone);

        // One rectangle for every run of dark modules in a row.
        var bars = new List<ModuleRectangle>();
        for (var row = 0; row < Size; row++)
        {
            for (int column = 0, start = 0; column <= Size; column++)
            {
                if (column < Size && _modules[row, column])
                {
                    continue;
                }

                if (column > start)
                {
                    bars.Add(new ModuleRectangle(quietZone + start, quietZone + row, column - start, 1));
                }

                start = column + 1;
            }
        }

        var side = Size + (2.0 * quietZone);
        return new ModuleDrawing(side, side, moduleSize, bars, foreground, background);
    }
}
