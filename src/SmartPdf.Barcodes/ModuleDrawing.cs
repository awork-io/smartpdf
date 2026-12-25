using System.Buffers;
using System.Globalization;
using System.Text;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Model;

namespace SmartPdf.Barcodes;

/// <summary>
/// Dark rectangles on a module grid with their background, written as SVG or as a PDF form. All rectangles go into one
/// path, so that viewers leave no seams between them.
/// </summary>
internal sealed class ModuleDrawing : IVectorGraphic
{
    private readonly double _columns;
    private readonly double _rows;
    private readonly double _moduleSize;
    private readonly IReadOnlyList<ModuleRectangle> _bars;
    private readonly Color _foreground;
    private readonly Color _background;

    internal ModuleDrawing(
        double columns, double rows, double moduleSize, IReadOnlyList<ModuleRectangle> bars, Color? foreground, Color? background)
    {
        _columns = columns;
        _rows = rows;
        _moduleSize = moduleSize;
        _bars = bars;
        _foreground = foreground ?? Color.Black;
        _background = background ?? Color.White;

        if (_foreground.A != byte.MaxValue)
        {
            throw new ArgumentException("The foreground must be opaque.", nameof(foreground));
        }

        if (_background.A is not (0 or byte.MaxValue))
        {
            throw new ArgumentException("The background must be opaque, or have alpha 0 to paint none.", nameof(background));
        }

        RequireLength(Width, nameof(moduleSize));
        RequireLength(Height, nameof(moduleSize));
    }

    public double Width => _columns * _moduleSize;

    public double Height => _rows * _moduleSize;

    /// <summary>Refuses a length that is not a finite number above zero.</summary>
    internal static void RequireLength(double value, string name)
    {
        if (!(value > 0 && double.IsFinite(value)))
        {
            throw new ArgumentOutOfRangeException(name, value, "A length is a finite number above zero.");
        }
    }

    internal string ToSvg()
    {
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Number(Width)}pt\" ");
        svg.Append(CultureInfo.InvariantCulture, $"height=\"{Number(Height)}pt\" viewBox=\"0 0 {Number(_columns)} {Number(_rows)}\" ");
        svg.Append("shape-rendering=\"crispEdges\">");
        if (_background.A != 0)
        {
            svg.Append(CultureInfo.InvariantCulture, $"<rect width=\"{Number(_columns)}\" height=\"{Number(_rows)}\" fill=\"{_background}\"/>");
        }

        svg.Append(CultureInfo.InvariantCulture, $"<path fill=\"{_foreground}\" d=\"");
        foreach (var bar in _bars)
        {
            svg.Append(CultureInfo.InvariantCulture, $"M{Number(bar.X)} {Number(bar.Y)}h{Number(bar.Width)}v{Number(bar.Height)}h-{Number(bar.Width)}z");
        }

        return svg.Append("\"/></svg>").ToString();
    }

    public void WriteFormXObject(CosWriter writer, CosIndirectReference reference)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(reference);

        var content = new ArrayBufferWriter<byte>();
        void Line(string line) => Encoding.ASCII.GetBytes(line + "\n", content);

        if (_background.A != 0)
        {
            Line(FillColour(_background));
            Line($"0 0 {Number(Width)} {Number(Height)} re");
            Line("f");
        }

        Line(FillColour(_foreground));
        foreach (var bar in _bars)
        {
            // PDF counts y from the bottom.
            var bottom = (_rows - bar.Y - bar.Height) * _moduleSize;
            Line($"{Number(bar.X * _moduleSize)} {Number(bottom)} {Number(bar.Width * _moduleSize)} {Number(bar.Height * _moduleSize)} re");
        }

        Line("f");

        var form = new CosStream(content.WrittenSpan.ToArray(), CosStreamCompression.Flate);
        form.Dictionary["Type"] = new CosName("XObject");
        form.Dictionary["Subtype"] = new CosName("Form");
        form.Dictionary["BBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosReal(Width), new CosReal(Height) };
        form.Dictionary["Resources"] = new CosDictionary();
        writer.WriteObject(reference, form);
    }

    private static string FillColour(Color colour)
    {
        static string Component(byte value) => Number(value / 255.0);

        return colour.R == colour.G && colour.G == colour.B
            ? $"{Component(colour.R)} g"
            : $"{Component(colour.R)} {Component(colour.G)} {Component(colour.B)} rg";
    }

    private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
