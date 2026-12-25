using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Imaging;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Content;

/// <summary>
/// Builds page content streams from positioned glyph runs, images and vector shapes, with marked content.
/// It records what is painted so that tagging can be checked.
/// </summary>
internal sealed class ContentStreamBuilder
{
    // Distance of a Bézier control point, as a share of the radius, that best approximates a quarter circle.
    private const double Kappa = 0.5522847498;

    private readonly ArrayBufferWriter<byte> _buffer = new();

    // One graphics state resource per opacity pair.
    private readonly Dictionary<(double Fill, double Stroke), CosName> _opacities = [];

    // Glyph codes and position adjustments that have not been written yet.
    private readonly List<byte> _codes = [];
    private CosArray _pending = [];

    private readonly List<PaintedContent> _painted = [];

    // Whether a tagged sequence or artifact is open. These never nest (ISO 14289-1 §7.1).
    private bool _marked;

    // Saved graphics states that are still open, in total and when the current marked sequence was opened.
    private int _saved;
    private int _savedOutside;

    /// <summary>Gets everything painted so far, in order.</summary>
    internal IReadOnlyList<PaintedContent> Painted => _painted;

    /// <summary>Gets a value indicating whether something was painted outside a tag or artifact.</summary>
    internal bool HasUnmarkedContent => _painted.Exists(static content => !content.IsMarked);

    /// <summary>
    /// Gets the <c>/ExtGState</c> resources the content refers to. The page's <c>/Resources</c> must contain them.
    /// </summary>
    internal CosDictionary GraphicsStates { get; } = [];

    /// <summary>Gets a value indicating whether a CMYK color was set, which PDF/A does not allow with an sRGB output intent.</summary>
    internal bool UsesDeviceCmyk { get; private set; }

    /// <summary>Opens a sequence that belongs to a structure element.</summary>
    internal void BeginMarkedContent(CosName tag, int mcid)
    {
        Open();
        Operands(tag, new CosDictionary { ["MCID"] = new CosInteger(mcid) });
        _buffer.Write("BDC\n"u8);
    }

    /// <summary>Opens a sequence that is not part of the document's content, such as a rule or page footer.</summary>
    internal void BeginArtifact()
    {
        Open();
        Operands(new CosName("Artifact"));
        _buffer.Write("BMC\n"u8);
    }

    /// <summary>Opens the text of a form field's appearance, which viewers replace when the value changes.</summary>
    internal void BeginVariableText()
    {
        Open();
        Operands(new CosName("Tx"));
        _buffer.Write("BMC\n"u8);
    }

    /// <summary>Closes the open sequence.</summary>
    internal void EndMarkedContent()
    {
        if (!_marked)
        {
            throw new InvalidOperationException("No marked content sequence is open.");
        }

        if (_saved != _savedOutside)
        {
            throw new InvalidOperationException("A graphics state saved inside the marked content sequence is still open.");
        }

        _marked = false;
        _buffer.Write("EMC\n"u8);
    }

    /// <summary>Saves the graphics state: colors, opacity, line style and clipping path.</summary>
    internal void SaveState()
    {
        _saved++;
        _buffer.Write("q\n"u8);
    }

    /// <summary>Restores the graphics state saved last.</summary>
    internal void RestoreState()
    {
        if (_saved == (_marked ? _savedOutside : 0))
        {
            throw new InvalidOperationException("No graphics state was saved in the current sequence.");
        }

        _saved--;
        _buffer.Write("Q\n"u8);
    }

    /// <summary>
    /// Maps the coordinates of everything painted next with the matrix [a b c d e f], until the graphics state
    /// saved before is restored.
    /// </summary>
    internal void Transform(double a, double b, double c, double d, double e, double f)
    {
        Operands(Number(a), Number(b), Number(c), Number(d), Number(e), Number(f));
        _buffer.Write("cm\n"u8);
    }

    /// <summary>Sets the thickness of stroked lines.</summary>
    /// <param name="width">The width in points; 0 is the thinnest line the device can show.</param>
    internal void SetLineWidth(double width)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        Operands(Number(width));
        _buffer.Write("w\n"u8);
    }

    /// <summary>Sets the shape of line ends.</summary>
    /// <param name="cap">The cap style.</param>
    internal void SetLineCap(LineCapStyle cap)
    {
        Operands(new CosInteger((int)cap));
        _buffer.Write("J\n"u8);
    }

    /// <summary>Sets the shape of corners between stroked segments.</summary>
    /// <param name="join">The join style.</param>
    internal void SetLineJoin(LineJoinStyle join)
    {
        Operands(new CosInteger((int)join));
        _buffer.Write("j\n"u8);
    }

    /// <summary>Sets the dash pattern of stroked lines.</summary>
    /// <param name="lengths">Alternating dash and gap lengths; empty draws solid lines.</param>
    /// <param name="phase">The distance into the pattern at which a line starts.</param>
    internal void SetDashPattern(ReadOnlySpan<double> lengths, double phase = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(phase);
        var pattern = new CosArray();
        var total = 0.0;
        foreach (var length in lengths)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length, nameof(lengths));
            var number = Number(length);
            total += number.Value;
            pattern.Add(number);
        }

        if (pattern.Count > 0 && total == 0)
        {
            throw new ArgumentException("A dash pattern cannot consist of zero lengths only.", nameof(lengths));
        }

        Operands(pattern, Number(phase));
        _buffer.Write("d\n"u8);
    }

    /// <summary>Sets the color used to fill shapes and text.</summary>
    /// <param name="color">The color.</param>
    internal void SetFillColor(ContentColor color) => SetColor(color, "g\n"u8, "rg\n"u8, "k\n"u8);

    /// <summary>Sets the color used to stroke lines and outlines.</summary>
    /// <param name="color">The color.</param>
    internal void SetStrokeColor(ContentColor color) => SetColor(color, "G\n"u8, "RG\n"u8, "K\n"u8);

    /// <summary>
    /// Sets the constant opacity of everything painted next. It adds an entry to <see cref="GraphicsStates"/>.
    /// </summary>
    /// <param name="fill">Opacity of fills, text and images, from 0 (invisible) to 1 (opaque).</param>
    /// <param name="stroke">Opacity of strokes, from 0 to 1.</param>
    internal void SetOpacity(double fill, double stroke)
    {
        var key = (Fill: Opacity(fill, nameof(fill)), Stroke: Opacity(stroke, nameof(stroke)));
        if (!_opacities.TryGetValue(key, out var name))
        {
            name = new CosName($"GS{_opacities.Count + 1}");
            _opacities.Add(key, name);
            GraphicsStates[name] = new CosDictionary
            {
                ["Type"] = new CosName("ExtGState"),
                ["ca"] = new CosReal(key.Fill),
                ["CA"] = new CosReal(key.Stroke),
            };
        }

        Operands(name);
        _buffer.Write("gs\n"u8);
    }

    /// <summary>
    /// Limits painting to a rectangle, until the graphics state saved before is restored.
    /// </summary>
    internal void ClipRectangle(double x, double y, double width, double height)
    {
        ThrowIfNegativeSize(width, height);
        RectanglePath(x, y, width, height);
        _buffer.Write("W\nn\n"u8);
    }

    /// <summary>
    /// Limits painting to a rectangle with rounded corners, until the graphics state saved before is restored.
    /// </summary>
    internal void ClipRoundedRectangle(double x, double y, double width, double height, double radius)
    {
        ThrowIfNegativeSize(width, height);
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        radius = Math.Min(radius, Math.Min(width, height) / 2);
        if (radius == 0)
        {
            ClipRectangle(x, y, width, height);
            return;
        }

        RoundedRectanglePath(x, y, width, height, radius);
        _buffer.Write("W\nn\n"u8);
    }

    /// <summary>Paints a rectangle.</summary>
    internal void DrawRectangle(double x, double y, double width, double height, PathPaint paint)
    {
        ThrowIfNegativeSize(width, height);
        RecordPaint();
        RectanglePath(x, y, width, height);
        Paint(paint);
    }

    /// <summary>Paints a rectangle with rounded corners.</summary>
    /// <param name="x">Left edge.</param>
    /// <param name="y">Bottom edge.</param>
    /// <param name="width">Width.</param>
    /// <param name="height">Height.</param>
    /// <param name="radius">Corner radius; limited to half the shorter side.</param>
    /// <param name="paint">Fill, stroke or both.</param>
    internal void DrawRoundedRectangle(double x, double y, double width, double height, double radius, PathPaint paint)
    {
        ThrowIfNegativeSize(width, height);
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        radius = Math.Min(radius, Math.Min(width, height) / 2);
        if (radius == 0)
        {
            DrawRectangle(x, y, width, height, paint);
            return;
        }

        RecordPaint();
        RoundedRectanglePath(x, y, width, height, radius);
        Paint(paint);
    }

    // Counter-clockwise from the start of the bottom edge.
    private void RoundedRectanglePath(double x, double y, double width, double height, double radius)
    {
        // How far the control points are from the corner of the surrounding rectangle.
        var inset = radius * (1 - Kappa);
        var (right, top) = (x + width, y + height);

        MoveTo(x + radius, y);
        LineTo(right - radius, y);
        CurveTo(right - inset, y, right, y + inset, right, y + radius);
        LineTo(right, top - radius);
        CurveTo(right, top - inset, right - inset, top, right - radius, top);
        LineTo(x + radius, top);
        CurveTo(x + inset, top, x, top - inset, x, top - radius);
        LineTo(x, y + radius);
        CurveTo(x, y + inset, x + inset, y, x + radius, y);
        _buffer.Write("h\n"u8);
    }

    /// <summary>Strokes a straight line, such as a divider rule, in the current line style.</summary>
    internal void DrawLine(double x1, double y1, double x2, double y2)
    {
        RecordPaint();
        MoveTo(x1, y1);
        LineTo(x2, y2);
        _buffer.Write("S\n"u8);
    }

    /// <summary>
    /// Paints solid borders inside a box. Top and bottom take the full width, left and right the height between
    /// them, so that translucent borders do not overlap. The graphics state is left unchanged.
    /// </summary>
    internal void DrawBorders(
        double x,
        double y,
        double width,
        double height,
        BorderSide top = default,
        BorderSide right = default,
        BorderSide bottom = default,
        BorderSide left = default)
    {
        ThrowIfNegativeSize(width, height);
        ArgumentOutOfRangeException.ThrowIfNegative(top.Width, nameof(top));
        ArgumentOutOfRangeException.ThrowIfNegative(right.Width, nameof(right));
        ArgumentOutOfRangeException.ThrowIfNegative(bottom.Width, nameof(bottom));
        ArgumentOutOfRangeException.ThrowIfNegative(left.Width, nameof(left));
        if (top.Width + right.Width + bottom.Width + left.Width == 0)
        {
            return;
        }

        // Borders wider than the box are cut off at the opposite side.
        var topWidth = Math.Min(top.Width, height);
        var bottomWidth = Math.Min(bottom.Width, height - topWidth);
        var leftWidth = Math.Min(left.Width, width);
        var rightWidth = Math.Min(right.Width, width - leftWidth);
        var between = height - topWidth - bottomWidth;

        SaveState();
        Side(top.Color, x, y + height - topWidth, width, topWidth);
        Side(right.Color, x + width - rightWidth, y + bottomWidth, rightWidth, between);
        Side(bottom.Color, x, y, width, bottomWidth);
        Side(left.Color, x, y + bottomWidth, leftWidth, between);
        RestoreState();

        void Side(ContentColor color, double sideX, double sideY, double sideWidth, double sideHeight)
        {
            if (sideWidth > 0 && sideHeight > 0)
            {
                SetFillColor(color);
                FillRectangle(sideX, sideY, sideWidth, sideHeight);
            }
        }
    }

    /// <summary>Fills a rectangle with the current fill colour (black by default).</summary>
    internal void FillRectangle(double x, double y, double width, double height)
    {
        RecordPaint();
        RectanglePath(x, y, width, height);
        Paint(PathPaint.Fill);
    }

    /// <summary>
    /// Draws an image upright into the box with its lower left corner at (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    internal void DrawImage(RasterImage image, CosName resourceName, double x, double y, double width, double height)
    {
        _painted.Add(new PaintedContent(Run: null, _marked, image));

        // An image fills the unit square with its first row at the top. The matrix places that square so that
        // the stored rows and columns end up where the orientation says.
        var (a, b, c, d, e, f) = image.Orientation switch
        {
            ImageOrientation.MirrorHorizontal => (-width, 0.0, 0.0, height, x + width, y),
            ImageOrientation.Rotate180 => (-width, 0.0, 0.0, -height, x + width, y + height),
            ImageOrientation.MirrorVertical => (width, 0.0, 0.0, -height, x, y + height),
            ImageOrientation.Transpose => (0.0, -height, -width, 0.0, x + width, y + height),
            ImageOrientation.Rotate90 => (0.0, -height, width, 0.0, x, y + height),
            ImageOrientation.Transverse => (0.0, height, width, 0.0, x, y),
            ImageOrientation.Rotate270 => (0.0, height, -width, 0.0, x + width, y),
            _ => (width, 0.0, 0.0, height, x, y),
        };

        _buffer.Write("q\n"u8);
        Operands(Number(a), Number(b), Number(c), Number(d), Number(e), Number(f));
        _buffer.Write("cm\n"u8);
        Operands(resourceName);
        _buffer.Write("Do\nQ\n"u8);
    }

    /// <summary>
    /// Draws a form XObject, scaled from its own coordinates, with its origin at (<paramref name="x"/>,
    /// <paramref name="y"/>). The <paramref name="text"/> of the form counts as painted here too.
    /// </summary>
    internal void DrawForm(
        CosName resourceName, double x, double y, double scaleX, double scaleY, IReadOnlyList<GlyphRun>? text = null)
    {
        ThrowIfNegativeSize(scaleX, scaleY);
        RecordPaint();
        foreach (var run in text ?? [])
        {
            _painted.Add(new PaintedContent(run, _marked));
        }

        _buffer.Write("q\n"u8);

        // The scale of a large drawing is small, so it needs more digits than a coordinate.
        Operands(new CosReal(Math.Round(scaleX, 8)), Number(0), Number(0), new CosReal(Math.Round(scaleY, 8)), Number(x), Number(y));
        _buffer.Write("cm\n"u8);
        Operands(resourceName);
        _buffer.Write("Do\nQ\n"u8);
    }

    /// <summary>Shows a run with its baseline origin at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    internal void ShowGlyphRun(GlyphRun run, EmbeddedFont font, CosName resourceName, double fontSize, double x, double y)
    {
        if (!ReferenceEquals(run.Font, font.Font))
        {
            throw new ArgumentException("The run was shaped with a different font.", nameof(font));
        }

        if (run.Glyphs.Count > 0)
        {
            _painted.Add(new PaintedContent(run, _marked));
        }

        _buffer.Write("BT\n"u8);
        Operands(resourceName, Number(fontSize));
        _buffer.Write("Tf\n"u8);
        Operands(Number(x), Number(y));
        _buffer.Write("Td\n"u8);

        var rise = 0;
        for (var i = 0; i < run.Glyphs.Count;)
        {
            var cluster = run.Glyphs[i].ClusterIndex;
            var end = i + 1;
            while (end < run.Glyphs.Count && run.Glyphs[end].ClusterIndex == cluster)
            {
                end++;
            }

            // /ToUnicode maps one glyph to one fixed text. Anything else needs /ActualText.
            var text = run.GetClusterText(cluster);
            var needsActualText = end - i > 1 || !font.TryMap(run.Glyphs[i].GlyphId, text);
            if (needsActualText)
            {
                Flush();
                BeginActualText(text);
            }

            for (; i < end; i++)
            {
                var glyph = run.Glyphs[i];
                font.Add(glyph.GlyphId);
                if (glyph.OffsetY != rise)
                {
                    Flush();
                    rise = glyph.OffsetY;
                    SetRise(rise * fontSize / font.Font.UnitsPerEm);
                }

                Show(font, glyph);
            }

            if (needsActualText)
            {
                Flush();
                _buffer.Write("EMC\n"u8);
            }
        }

        Flush();
        if (rise != 0)
        {
            SetRise(0);
        }

        _buffer.Write("ET\n"u8);
    }

    /// <summary>Returns the content as a compressed stream object.</summary>
    internal CosStream ToStream()
    {
        if (_marked)
        {
            throw new InvalidOperationException("A marked content sequence is still open.");
        }

        if (_saved > 0)
        {
            throw new InvalidOperationException("A saved graphics state was not restored.");
        }

        return new CosStream(_buffer.WrittenSpan.ToArray(), CosStreamCompression.Flate);
    }

    private void Open()
    {
        if (_marked)
        {
            throw new InvalidOperationException("Marked content sequences cannot nest.");
        }

        _marked = true;
        _savedOutside = _saved;
    }

    private static CosReal Number(double value) => new(Math.Round(value, 4));

    // Written so that NaN is rejected too.
    private static double Opacity(double value, string name) => value is >= 0 and <= 1
        ? Math.Round(value, 4)
        : throw new ArgumentOutOfRangeException(name, value, "Opacity is between 0 and 1.");

    private static void ThrowIfNegativeSize(double width, double height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
    }

    private void RecordPaint() => _painted.Add(new PaintedContent(Run: null, _marked));

    private void SetColor(ContentColor color, ReadOnlySpan<byte> gray, ReadOnlySpan<byte> rgb, ReadOnlySpan<byte> cmyk)
    {
        switch (color.Space)
        {
            case ContentColorSpace.Gray:
                Operands(Number(color.First));
                _buffer.Write(gray);
                break;
            case ContentColorSpace.Rgb:
                Operands(Number(color.First), Number(color.Second), Number(color.Third));
                _buffer.Write(rgb);
                break;
            default:
                UsesDeviceCmyk = true;
                Operands(Number(color.First), Number(color.Second), Number(color.Third), Number(color.Fourth));
                _buffer.Write(cmyk);
                break;
        }
    }

    private void RectanglePath(double x, double y, double width, double height)
    {
        Operands(Number(x), Number(y), Number(width), Number(height));
        _buffer.Write("re\n"u8);
    }

    private void MoveTo(double x, double y)
    {
        Operands(Number(x), Number(y));
        _buffer.Write("m\n"u8);
    }

    private void LineTo(double x, double y)
    {
        Operands(Number(x), Number(y));
        _buffer.Write("l\n"u8);
    }

    private void CurveTo(double x1, double y1, double x2, double y2, double x3, double y3)
    {
        Operands(Number(x1), Number(y1), Number(x2), Number(y2), Number(x3), Number(y3));
        _buffer.Write("c\n"u8);
    }

    private void Paint(PathPaint paint) => _buffer.Write(paint switch
    {
        PathPaint.Fill => "f\n"u8,
        PathPaint.Stroke => "S\n"u8,
        PathPaint.FillAndStroke => "B\n"u8,
        _ => throw new ArgumentOutOfRangeException(nameof(paint), paint, "Unknown paint."),
    });

    private void Show(EmbeddedFont font, ShapedGlyph glyph)
    {
        // TJ numbers move left, in 1000-unit text space.
        var offset = font.ToTextSpace(glyph.OffsetX);
        Adjust(-offset);
        Span<byte> code = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(code, glyph.GlyphId);
        _codes.AddRange(code);

        // The viewer advances by the font width; correct to the shaper's advance and undo the offset.
        var width = font.ToTextSpace(font.Font.GetAdvanceWidth(glyph.GlyphId));
        Adjust(width + offset - font.ToTextSpace(glyph.AdvanceX));
    }

    private void Adjust(double amount)
    {
        var rounded = Number(amount);
        if (rounded.Value != 0)
        {
            EndString();
            _pending.Add(rounded);
        }
    }

    private void EndString()
    {
        if (_codes.Count > 0)
        {
            _pending.Add(new CosString(_codes.ToArray(), CosStringFormat.Hex));
            _codes.Clear();
        }
    }

    private void Flush()
    {
        EndString();
        if (_pending.Count == 0)
        {
            return;
        }

        if (_pending is [CosString single])
        {
            Operands(single);
            _buffer.Write("Tj\n"u8);
        }
        else
        {
            Operands(_pending);
            _buffer.Write("TJ\n"u8);
        }

        _pending = [];
    }

    private void SetRise(double rise)
    {
        Operands(Number(rise));
        _buffer.Write("Ts\n"u8);
    }

    private void BeginActualText(string text)
    {
        byte[] bytes = [0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(text)];
        Operands(new CosName("Span"), new CosDictionary { ["ActualText"] = new CosString(bytes, CosStringFormat.Hex) });
        _buffer.Write("BDC\n"u8);
    }

    // Content stream operands use the same syntax as COS objects.
    private void Operands(params ReadOnlySpan<CosObject> operands)
    {
        var serializer = new CosSerializer(_buffer, transform: null, owner: null);
        foreach (var operand in operands)
        {
            serializer.Write(operand);
            _buffer.Write(" "u8);
        }
    }
}
