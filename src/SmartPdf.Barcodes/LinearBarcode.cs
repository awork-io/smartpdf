using SmartPdf.Core.Content;
using SmartPdf.Core.Model;

namespace SmartPdf.Barcodes;

/// <summary>The bars and spaces of one Code 128 or EAN-13 barcode. It does not change.</summary>
public sealed class LinearBarcode
{
    private const double DefaultModuleWidth = 1;
    private const double DefaultBarHeight = 50;

    // How far EAN guard bars reach below the other bars.
    private const int GuardModules = 5;

    private readonly bool[] _modules;

    // The modules of the guard bars, or nothing when the symbology has none that are longer.
    private readonly bool[]? _guards;

    internal LinearBarcode(string data, bool[] modules, int leftQuietZone, int rightQuietZone, bool[]? guards = null)
    {
        Data = data;
        _modules = modules;
        LeftQuietZone = leftQuietZone;
        RightQuietZone = rightQuietZone;
        _guards = guards;
    }

    /// <summary>Gets what a scanner reads, for EAN-13 with the check digit.</summary>
    public string Data { get; }

    /// <summary>Gets the width of the symbol in modules, without the quiet zones.</summary>
    public int ModuleCount => _modules.Length;

    /// <summary>Gets the light margin in modules that the symbology needs on the left.</summary>
    public int LeftQuietZone { get; }

    /// <summary>Gets the light margin in modules that the symbology needs on the right.</summary>
    public int RightQuietZone { get; }

    /// <summary>Gets whether a module is part of a bar.</summary>
    /// <param name="module">The module, counted from the left.</param>
    public bool this[int module]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(module);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(module, ModuleCount);
            return _modules[module];
        }
    }

    /// <summary>Returns the barcode as SVG markup, ready to be the resource of an <see cref="Image"/>.</summary>
    /// <param name="moduleWidth">The width of a module in points.</param>
    /// <param name="barHeight">The height of the bars in points. EAN guard bars reach 5 modules further.</param>
    /// <param name="quietZone">The light margin in modules on both sides; what the symbology needs when not set.</param>
    /// <param name="foreground">The colour of the bars; black when not set. It must be opaque.</param>
    /// <param name="background">The colour behind the bars; white when not set. Alpha 0 paints nothing.</param>
    /// <returns>The markup.</returns>
    public string ToSvg(
        double moduleWidth = DefaultModuleWidth,
        double barHeight = DefaultBarHeight,
        int? quietZone = null,
        Color? foreground = null,
        Color? background = null) =>
        Draw(moduleWidth, barHeight, quietZone, foreground, background).ToSvg();

    /// <summary>Returns the barcode as a vector graphic of one path.</summary>
    /// <param name="moduleWidth">The width of a module in points.</param>
    /// <param name="barHeight">The height of the bars in points. EAN guard bars reach 5 modules further.</param>
    /// <param name="quietZone">The light margin in modules on both sides; what the symbology needs when not set.</param>
    /// <param name="foreground">The colour of the bars; black when not set. It must be opaque.</param>
    /// <param name="background">The colour behind the bars; white when not set. Alpha 0 paints nothing.</param>
    /// <returns>The graphic.</returns>
    public IVectorGraphic ToVectorGraphic(
        double moduleWidth = DefaultModuleWidth,
        double barHeight = DefaultBarHeight,
        int? quietZone = null,
        Color? foreground = null,
        Color? background = null) =>
        Draw(moduleWidth, barHeight, quietZone, foreground, background);

    private ModuleDrawing Draw(double moduleWidth, double barHeight, int? quietZone, Color? foreground, Color? background)
    {
        ModuleDrawing.RequireLength(moduleWidth, nameof(moduleWidth));
        ModuleDrawing.RequireLength(barHeight, nameof(barHeight));
        if (quietZone is { } zone)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(zone, nameof(quietZone));
        }

        var left = quietZone ?? LeftQuietZone;
        var right = quietZone ?? RightQuietZone;
        var height = barHeight / moduleWidth;
        var bars = new List<ModuleRectangle>();
        for (var start = 0; start < ModuleCount;)
        {
            var end = start + 1;
            while (end < ModuleCount && _modules[end] == _modules[start] && IsGuard(end) == IsGuard(start))
            {
                end++;
            }

            if (_modules[start])
            {
                bars.Add(new ModuleRectangle(left + start, 0, end - start, height + (IsGuard(start) ? GuardModules : 0)));
            }

            start = end;
        }

        return new ModuleDrawing(
            left + ModuleCount + (double)right, height + (_guards is null ? 0 : GuardModules), moduleWidth, bars, foreground, background);
    }

    private bool IsGuard(int module) => _guards is not null && _guards[module];
}
