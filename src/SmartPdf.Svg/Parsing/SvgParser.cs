using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Parsing;

/// <summary>
/// Walks the XML tree and turns it into display list commands, resolving styles, transforms and <c>use</c>.
/// </summary>
internal sealed class SvgParser
{
    private const string SvgNamespace = "http://www.w3.org/2000/svg";
    private const string XLinkNamespace = "http://www.w3.org/1999/xlink";

    // Bounds for hostile input, such as use elements that multiply each other.
    private const int MaximumElements = 100_000;
    private const int MaximumSegments = 1_000_000;
    private const int MaximumDepth = 64;
    private const int MaximumDashes = 64;
    private const long MaximumCharacters = 64 * 1024 * 1024;
    private const int MaximumDocumentCharacters = 16 * 1024 * 1024;
    private const double MaximumSize = 1_000_000;

    // Properties that change the picture but are not supported.
    private static readonly string[] UnsupportedProperties =
        ["filter", "mask", "marker", "marker-start", "marker-mid", "marker-end", "vector-effect", "mix-blend-mode", "paint-order"];

    // Text properties that are not supported. Their initial values change nothing.
    private static readonly string[] UnsupportedTextProperties =
    [
        "letter-spacing", "word-spacing", "text-decoration", "dominant-baseline", "alignment-baseline", "baseline-shift",
        "writing-mode", "textLength", "rotate", "font", "font-variant", "font-stretch",
    ];

    private readonly SvgDiagnosticCollector _diagnostics = new();
    private readonly Dictionary<string, XElement> _ids = new(StringComparer.Ordinal);
    private readonly HashSet<XElement> _used = [];
    private int _elements;
    private int _segments;
    private long _characters;
    private bool _stopped;

    // What percentages refer to: the size of the viewBox, or of the viewport without one.
    private double _viewWidth;
    private double _viewHeight;

    // The bounding boxes being measured, one per element with an objectBoundingBox clip path.
    private readonly List<SvgBoundsFrame> _frames = [];

    // Created once the viewport is known.
    private SvgGradientResolver _gradients = null!;
    private SvgClipResolver _clips = null!;

    private double Diagonal => Math.Sqrt(((_viewWidth * _viewWidth) + (_viewHeight * _viewHeight)) / 2);

    /// <summary>What horizontal percentages refer to.</summary>
    internal double ViewWidth => _viewWidth;

    /// <summary>What vertical percentages refer to.</summary>
    internal double ViewHeight => _viewHeight;

    internal static SvgGraphic Parse(string svg) => new SvgParser().Run(svg);

    private SvgGraphic Run(string svg)
    {
        if (svg.Length > MaximumDocumentCharacters)
        {
            return Refuse();
        }

        XDocument document;
        try
        {
            var markup = svg.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');

            // The tree is only built once the markup is known to be of bounded size and depth.
            if (!IsWithinLimits(markup))
            {
                return Refuse();
            }

            using var reader = Reader(markup);
            document = XDocument.Load(reader);
        }
        catch (XmlException exception)
        {
            _diagnostics.Error(SvgDiagnosticCollector.NotXml, string.Empty, $"The SVG is not well-formed XML: {exception.Message}", "Fix the XML.");
            return Empty();
        }

        var root = document.Root!;
        if (root.Name.LocalName != "svg" || !IsSvg(root))
        {
            _diagnostics.Error(
                SvgDiagnosticCollector.NotSvg,
                string.Empty,
                $"The root element is <{root.Name.LocalName}>, not an SVG <svg>.",
                "Pass an SVG document.");
            return Empty();
        }

        foreach (var element in root.DescendantsAndSelf())
        {
            if ((string?)element.Attribute("id") is { } id)
            {
                _ids.TryAdd(id, element);
            }
        }

        const string path = "/svg";
        if (!TryViewport(root, path, out var width, out var height, out var viewport))
        {
            return Empty();
        }

        _gradients = new SvgGradientResolver(_ids, _diagnostics, Properties, _viewWidth, _viewHeight);
        _clips = new SvgClipResolver(this, _diagnostics);
        var properties = Properties(root, path);
        List<SvgCommand> commands = [];
        if (properties.GetValueOrDefault("display") != "none")
        {
            var style = Resolve(new SvgStyle(), properties, path);
            var opacity = Opacity(properties, "opacity", 1, path);
            Clipped(
                properties,
                viewport,
                opacity,
                path,
                commands,
                painted => Children(root, style, viewport, path, 0, painted));
        }

        return new SvgGraphic(width, height, [.. commands], _diagnostics.ToList());
    }

    private SvgGraphic Empty() => new(0, 0, [], _diagnostics.ToList());

    private SvgGraphic Refuse()
    {
        _diagnostics.Error(SvgDiagnosticCollector.LimitExceeded, string.Empty, "The SVG is too large or too deeply nested and was not read.", "Simplify the drawing.");
        return Empty();
    }

    // A DOCTYPE is common in exported files. It is skipped: nothing external is loaded or expanded.
    private static XmlReader Reader(string markup) =>
        XmlReader.Create(new StringReader(markup), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });

    // Reads node by node and stops at the first element over a limit.
    private static bool IsWithinLimits(string markup)
    {
        using var reader = Reader(markup);
        var elements = 0;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && (++elements > MaximumElements || reader.Depth > MaximumDepth))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool IsSvg(XElement element) => element.Name.NamespaceName is SvgNamespace or "";

    internal XElement? ElementById(string id) => _ids.TryGetValue(id, out var element) && IsSvg(element) ? element : null;

    // The size of the graphic, and the transform from the viewBox onto it (SVG 1.1 §7).
    private bool TryViewport(XElement root, string path, out double width, out double height, out SvgMatrix viewport)
    {
        (width, height, viewport) = (0, 0, SvgMatrix.Identity);

        var box = default((double X, double Y, double Width, double Height)?);
        if ((string?)root.Attribute("viewBox") is { } viewBox)
        {
            var scanner = new SvgNumberScanner(viewBox);
            if (scanner.TryReadNumber(out var x) && scanner.TryReadNumber(out var y)
                && scanner.TryReadNumber(out var w) && scanner.TryReadNumber(out var h) && scanner.AtEnd
                && w > 0 && h > 0)
            {
                box = (x, y, w, h);
            }
            else
            {
                _diagnostics.Error(SvgDiagnosticCollector.InvalidSize, path, $"viewBox \"{viewBox}\" is invalid.", "Use \"min-x min-y width height\" with a positive size.");
                return false;
            }
        }

        var givenWidth = RootLength(root, "width", path);
        var givenHeight = RootLength(root, "height", path);
        if (givenWidth <= 0 || givenHeight <= 0)
        {
            _diagnostics.Error(SvgDiagnosticCollector.InvalidSize, path, "width and height must be positive.", "Remove them or use positive lengths.");
            return false;
        }

        if (box is { } view)
        {
            width = givenWidth ?? (givenHeight is { } h ? h * view.Width / view.Height : view.Width);
            height = givenHeight ?? (givenWidth is { } w ? w * view.Height / view.Width : view.Height);
        }
        else
        {
            if (givenWidth is null || givenHeight is null)
            {
                _diagnostics.Warning(SvgDiagnosticCollector.DefaultSize, path, "The SVG has no size; 300 × 150 is used.", "Add a viewBox, or width and height.");
            }

            (width, height) = (givenWidth ?? 300, givenHeight ?? 150);
        }

        if (!(width <= MaximumSize && height <= MaximumSize && width >= 1e-3 && height >= 1e-3))
        {
            _diagnostics.Error(SvgDiagnosticCollector.InvalidSize, path, "The size of the SVG is out of range.", $"Use a size between 0.001 and {MaximumSize:0}.");
            return false;
        }

        (_viewWidth, _viewHeight) = box is { } size ? (size.Width, size.Height) : (width, height);
        if (box is { } source)
        {
            viewport = Fit((string?)root.Attribute("preserveAspectRatio"), source, width, height);
        }

        return true;
    }

    private double? RootLength(XElement root, string name, string path)
    {
        // A percentage refers to a surrounding page, which a PDF form does not have.
        var text = ((string?)root.Attribute(name))?.Trim();
        if (text is null or "auto" || text.EndsWith('%'))
        {
            return null;
        }

        if (SvgValueParser.TryLength(text, 0, out var value))
        {
            return value;
        }

        Invalid(path, name, text);
        return null;
    }

    private static SvgMatrix Fit(string? preserveAspectRatio, (double X, double Y, double Width, double Height) box, double width, double height)
    {
        var parts = (preserveAspectRatio ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var align = parts.Length > 0 ? parts[0] : "xMidYMid";
        var (scaleX, scaleY) = (width / box.Width, height / box.Height);
        if (align != "none")
        {
            scaleX = scaleY = parts.Length > 1 && parts[1] == "slice" ? Math.Max(scaleX, scaleY) : Math.Min(scaleX, scaleY);
        }

        var x = align.StartsWith("xMin", StringComparison.Ordinal) ? 0 : align.StartsWith("xMax", StringComparison.Ordinal) ? 1 : 0.5;
        var y = align.EndsWith("YMin", StringComparison.Ordinal) ? 0 : align.EndsWith("YMax", StringComparison.Ordinal) ? 1 : 0.5;
        return new SvgMatrix(
            scaleX,
            0,
            0,
            scaleY,
            ((width - (box.Width * scaleX)) * x) - (box.X * scaleX),
            ((height - (box.Height * scaleY)) * y) - (box.Y * scaleY));
    }

    private void Children(XElement parent, SvgStyle style, SvgMatrix transform, string path, int depth, List<SvgCommand> output)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var child in parent.Elements())
        {
            if (_stopped)
            {
                return;
            }

            var name = child.Name.LocalName;
            var index = counts.GetValueOrDefault(name) + 1;
            counts[name] = index;

            // Elements of other namespaces are editor data and are not part of the drawing.
            if (IsSvg(child))
            {
                Element(child, style, transform, $"{path}/{name}[{index}]", depth + 1, output);
            }
        }
    }

    private void Element(XElement element, SvgStyle parent, SvgMatrix transform, string path, int depth, List<SvgCommand> output)
    {
        if (!TryCountElement(element, path, depth))
        {
            return;
        }

        var name = element.Name.LocalName;
        switch (name)
        {
            // Gradients and clip paths paint nothing by themselves; they are read when something refers to them.
            case "title" or "desc" or "metadata" or "linearGradient" or "radialGradient" or "clipPath":
                return;
            case "defs":
                Definitions(element, path);
                return;
            case "g" or "a" or "use" or "path" or "rect" or "circle" or "ellipse" or "line" or "polyline" or "polygon" or "text":
                break;
            default:
                Dropped(name, path);
                return;
        }

        var properties = Properties(element, path);
        if (properties.GetValueOrDefault("display") == "none")
        {
            return;
        }

        var style = Resolve(parent, properties, path);
        var opacity = Opacity(properties, "opacity", 1, path);
        if ((string?)element.Attribute("transform") is { } text)
        {
            if (SvgTransformParser.TryParse(text, out var own))
            {
                transform = transform.Multiply(own);
            }
            else
            {
                Invalid(path, "transform", text);
            }
        }

        // The x and y of a use element are part of its own coordinates (SVG 1.1 §5.6).
        var space = name == "use"
            ? transform.Multiply(new SvgMatrix(1, 0, 0, 1, Length(element, "x", _viewWidth, path) ?? 0, Length(element, "y", _viewHeight, path) ?? 0))
            : transform;
        Clipped(properties, space, opacity, path, output, painted =>
        {
            switch (name)
            {
                case "g" or "a":
                    Children(element, style, space, path, depth, painted);
                    break;
                case "use":
                    Use(element, style, space, path, depth, painted);
                    break;
                case "text":
                    Text(element, style, space, path, depth, painted);
                    break;
                default:
                    Shape(element, style, space, path, painted);
                    break;
            }
        });
    }

    // Paints an element, applies its opacity and limits it to its clip path.
    private void Clipped(
        Dictionary<string, string> properties,
        SvgMatrix space,
        double opacity,
        string path,
        List<SvgCommand> output,
        Action<List<SvgCommand>> paint)
    {
        var clip = _clips.Find(properties, path);
        SvgBoundsFrame? frame = null;
        var determinant = (space.A * space.D) - (space.B * space.C);
        if (clip is { BoundingBox: true } && Math.Abs(determinant) >= 1e-12)
        {
            frame = new SvgBoundsFrame(Invert(space, determinant));
            _frames.Add(frame);
        }

        List<SvgCommand> painted = [];
        paint(painted);
        if (frame is not null)
        {
            _frames.Remove(frame);
        }

        if (clip is null)
        {
            Composite(painted, opacity, path, output);
            return;
        }

        List<SvgCommand> composed = [];
        Composite(painted, opacity, path, composed);
        output.AddRange(_clips.Apply(clip, space, frame, composed, path));
    }

    private static SvgMatrix Invert(SvgMatrix matrix, double determinant) => new(
        matrix.D / determinant,
        -matrix.B / determinant,
        -matrix.C / determinant,
        matrix.A / determinant,
        ((matrix.C * matrix.F) - (matrix.D * matrix.E)) / determinant,
        ((matrix.B * matrix.E) - (matrix.A * matrix.F)) / determinant);

    private void Text(XElement element, SvgStyle style, SvgMatrix transform, string path, int depth, List<SvgCommand> output)
    {
        var spans = new SvgTextReader(this, _diagnostics).Read(element, style, path, depth);
        var determinant = (transform.A * transform.D) - (transform.B * transform.C);
        if (spans.Count == 0 || Math.Abs(determinant) < 1e-12)
        {
            return;
        }

        if (!IsInRange(transform))
        {
            _diagnostics.Warning(SvgDiagnosticCollector.InvalidValue, path, "The coordinates are out of range; the text is not drawn.", "Use smaller coordinates and scales.");
            return;
        }

        foreach (var frame in _frames)
        {
            frame.HasText = true;
        }

        if (spans.Any(static span => span.Fill is not null))
        {
            output.Add(new SvgTextCommand(path, spans, transform));
        }
    }

    // Opacity applies to the element as a whole. One single paint can take it directly; anything else needs a group.
    private static void Composite(List<SvgCommand> commands, double opacity, string path, List<SvgCommand> output)
    {
        if (opacity >= 1)
        {
            output.AddRange(commands);
        }
        else if (opacity > 0 && commands is [SvgPathCommand { Stroke: null, Fill: { } fill } filled])
        {
            output.Add(filled with { Fill = fill with { Opacity = fill.Opacity * opacity } });
        }
        else if (opacity > 0 && commands is [SvgPathCommand { Fill: null, Stroke: { } stroke } stroked])
        {
            output.Add(stroked with { Stroke = stroke with { Opacity = stroke.Opacity * opacity } });
        }
        else if (opacity > 0 && commands.Count > 0)
        {
            output.Add(new SvgGroupCommand(path, opacity, [.. commands]));
        }
    }

    // Definitions paint nothing until used, but unsupported ones are still reported.
    private void Definitions(XElement definitions, string path)
    {
        foreach (var element in definitions.Descendants().Where(IsSvg).Take(MaximumElements))
        {
            var name = element.Name.LocalName;
            if (name is "filter" or "mask" or "pattern" or "marker" or "style" or "script" or "foreignObject" or "symbol")
            {
                Dropped(name, $"{path}/{name}");
            }
        }
    }

    private void Use(XElement element, SvgStyle style, SvgMatrix transform, string path, int depth, List<SvgCommand> output)
    {
        var href = Href(element);
        if (href is null || !href.StartsWith('#') || !_ids.TryGetValue(href[1..], out var target) || !IsSvg(target))
        {
            _diagnostics.Warning(SvgDiagnosticCollector.BrokenReference, path, $"<use> cannot find \"{href}\"; only elements of this document can be used.", "Reference an existing id as \"#id\".");
            return;
        }

        // A cycle: the target is being drawn already, or contains this use element.
        if (element.AncestorsAndSelf().Contains(target) || !_used.Add(target))
        {
            _diagnostics.Warning(SvgDiagnosticCollector.BrokenReference, path, $"<use> of \"{href}\" refers to itself.", "Remove the cycle.");
            return;
        }

        Element(target, style, transform, $"{path}/{target.Name.LocalName}", depth + 1, output);
        _used.Remove(target);
    }

    internal static string? Href(XElement element) =>
        (string?)element.Attribute("href") ?? (string?)element.Attribute(XName.Get("href", XLinkNamespace));

    private void Shape(XElement element, SvgStyle style, SvgMatrix transform, string path, List<SvgCommand> output)
    {
        var name = element.Name.LocalName;
        if (Outline(element, path, boundingBox: false) is not { } outline)
        {
            return;
        }

        // Shapes without paint count for the bounding box too.
        if (outline.DrawsSomething && outline.IsInRange && IsInRange(transform))
        {
            foreach (var frame in _frames)
            {
                frame.Add(outline.Segments, transform);
            }
        }

        // A line encloses nothing, so it has no fill. A transform that flattens everything draws nothing.
        var fill = name == "line" ? null : Fill(style, outline.Segments);
        var stroke = Stroke(style);
        var determinant = (transform.A * transform.D) - (transform.B * transform.C);
        if (!style.Visible || (fill is null && stroke is null) || !outline.DrawsSomething || Math.Abs(determinant) < 1e-12)
        {
            return;
        }

        if (!outline.IsInRange || !IsInRange(transform))
        {
            _diagnostics.Warning(SvgDiagnosticCollector.InvalidValue, path, "The coordinates are out of range; the shape is not drawn.", "Use smaller coordinates and scales.");
            return;
        }

        output.Add(new SvgPathCommand(path, [.. outline.Segments], transform, fill, stroke));
    }

    /// <summary>
    /// The path of a shape element, or <see langword="null"/> when a limit is reached. With
    /// <paramref name="boundingBox"/>, percentages refer to a box of size 1.
    /// </summary>
    internal SvgPathBuilder? Outline(XElement element, string path, bool boundingBox)
    {
        var (width, height) = (_viewWidth, _viewHeight);
        if (boundingBox)
        {
            (_viewWidth, _viewHeight) = (1, 1);
        }

        var outline = new SvgPathBuilder();
        var name = element.Name.LocalName;
        switch (name)
        {
            case "path":
                var data = (string?)element.Attribute("d") ?? string.Empty;
                if (data.Trim() != "none" && !SvgPathParser.Parse(data, outline, MaximumSegments - _segments))
                {
                    if (_segments + outline.Segments.Count >= MaximumSegments)
                    {
                        Stop(path);
                    }
                    else
                    {
                        _diagnostics.Warning(SvgDiagnosticCollector.InvalidPath, path, "The path data has an error; the path is drawn up to it.", "Fix the d attribute.");
                    }
                }

                break;
            case "rect":
                Rectangle(element, outline, path);
                break;
            case "circle":
                var radius = Size(element, "r", Diagonal, path) ?? 0;
                if (radius > 0)
                {
                    outline.Ellipse(Length(element, "cx", _viewWidth, path) ?? 0, Length(element, "cy", _viewHeight, path) ?? 0, radius, radius);
                }

                break;
            case "ellipse":
                var ownX = Size(element, "rx", _viewWidth, path);
                var ownY = Size(element, "ry", _viewHeight, path);
                var (rx, ry) = (ownX ?? ownY ?? 0, ownY ?? ownX ?? 0);
                if (rx > 0 && ry > 0)
                {
                    outline.Ellipse(Length(element, "cx", _viewWidth, path) ?? 0, Length(element, "cy", _viewHeight, path) ?? 0, rx, ry);
                }

                break;
            case "line":
                outline.MoveTo(new SvgPoint(Length(element, "x1", _viewWidth, path) ?? 0, Length(element, "y1", _viewHeight, path) ?? 0));
                outline.LineTo(new SvgPoint(Length(element, "x2", _viewWidth, path) ?? 0, Length(element, "y2", _viewHeight, path) ?? 0));
                break;
            default:
                Polygon(element, outline, path, close: name == "polygon");
                break;
        }

        (_viewWidth, _viewHeight) = (width, height);
        return TryCountSegments(outline.Segments.Count, path) ? outline : null;
    }

    private static bool IsInRange(SvgMatrix matrix)
    {
        ReadOnlySpan<double> values = [matrix.A, matrix.B, matrix.C, matrix.D, matrix.E, matrix.F];
        foreach (var value in values)
        {
            if (!(Math.Abs(value) <= SvgNumberScanner.Limit))
            {
                return false;
            }
        }

        return true;
    }

    private void Rectangle(XElement element, SvgPathBuilder outline, string path)
    {
        var width = Size(element, "width", _viewWidth, path) ?? 0;
        var height = Size(element, "height", _viewHeight, path) ?? 0;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var ownX = Size(element, "rx", _viewWidth, path);
        var ownY = Size(element, "ry", _viewHeight, path);
        outline.Rectangle(
            Length(element, "x", _viewWidth, path) ?? 0,
            Length(element, "y", _viewHeight, path) ?? 0,
            width,
            height,
            ownX ?? ownY ?? 0,
            ownY ?? ownX ?? 0);
    }

    private void Polygon(XElement element, SvgPathBuilder outline, string path, bool close)
    {
        var text = (string?)element.Attribute("points") ?? string.Empty;
        var scanner = new SvgNumberScanner(text);
        var first = true;
        while (!scanner.AtEnd && outline.Segments.Count < MaximumSegments - _segments)
        {
            if (!scanner.TryReadNumber(out var x) || !scanner.TryReadNumber(out var y))
            {
                Invalid(path, "points", text);
                break;
            }

            if (first)
            {
                outline.MoveTo(new SvgPoint(x, y));
                first = false;
            }
            else
            {
                outline.LineTo(new SvgPoint(x, y));
            }
        }

        if (close)
        {
            outline.Close();
        }
    }

    private SvgFill? Fill(SvgStyle style, IReadOnlyList<SvgPathSegment> segments)
    {
        if (style.Fill.Gradient is { } gradient && style.FillOpacity > 0
            && _gradients.TryFill(gradient, segments, style.FillOpacity, style.FillRule, out var fill))
        {
            return fill;
        }

        var color = style.Fill.IsCurrentColor ? style.Color : style.Fill.Color;
        return color is { A: > 0 } paint && style.FillOpacity > 0
            ? new SvgFill(Color.Rgb(paint.R, paint.G, paint.B), style.FillOpacity * paint.A / 255, style.FillRule)
            : null;
    }

    private static SvgStroke? Stroke(SvgStyle style)
    {
        var color = style.Stroke.IsCurrentColor ? style.Color : style.Stroke.Color;

        // A width of 0 means no stroke in SVG, but the thinnest visible line in PDF.
        if (color is not { A: > 0 } paint || style.StrokeOpacity <= 0 || style.StrokeWidth < 1e-6)
        {
            return null;
        }

        var period = style.DashArray.Sum();
        var dashes = period < 1e-4 ? [] : style.DashArray;
        var offset = 0.0;
        if (dashes.Count > 0)
        {
            // PDF 1.x has no negative phase, and an odd list repeats after twice its length.
            var cycle = dashes.Count % 2 == 0 ? period : 2 * period;
            offset = ((style.DashOffset % cycle) + cycle) % cycle;
        }

        return new SvgStroke(
            Color.Rgb(paint.R, paint.G, paint.B),
            style.StrokeOpacity * paint.A / 255,
            style.StrokeWidth,
            style.LineCap,
            style.LineJoin,
            style.MiterLimit,
            dashes,
            offset);
    }

    // Presentation attributes, overridden by the declarations of the style attribute.
    internal Dictionary<string, string> Properties(XElement element, string path)
    {
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var attribute in element.Attributes())
        {
            if (attribute.Name.NamespaceName.Length == 0)
            {
                properties[attribute.Name.LocalName] = attribute.Value.Trim();
            }
        }

        if (properties.Remove("style", out var declarations))
        {
            foreach (var declaration in declarations.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var colon = declaration.IndexOf(':');
                if (colon > 0)
                {
                    var value = declaration[(colon + 1)..].Replace("!important", string.Empty, StringComparison.OrdinalIgnoreCase);
                    properties[declaration[..colon].Trim().ToLowerInvariant()] = value.Trim();
                }
            }
        }

        foreach (var name in UnsupportedProperties)
        {
            if (properties.TryGetValue(name, out var value) && value is not ("none" or "normal" or ""))
            {
                _diagnostics.Warning(SvgDiagnosticCollector.DroppedFeature, path, $"{name} is not supported; the element is drawn without it.", "Flatten the effect into paths before import.");
            }
        }

        return properties;
    }

    internal SvgStyle Resolve(SvgStyle style, Dictionary<string, string> properties, string path)
    {
        foreach (var (name, value) in properties)
        {
            if (value is "inherit" or "")
            {
                continue;
            }

            switch (name)
            {
                case "color":
                    if (SvgValueParser.TryColor(value, out var color))
                    {
                        style = style with { Color = color };
                    }
                    else if (!value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
                    {
                        Invalid(path, name, value);
                    }

                    break;
                case "fill":
                    style = style with { Fill = Paint(value, name, path) ?? style.Fill };
                    break;
                case "stroke":
                    style = style with { Stroke = Paint(value, name, path) ?? style.Stroke };
                    break;
                case "fill-opacity":
                    style = style with { FillOpacity = Opacity(properties, name, style.FillOpacity, path) };
                    break;
                case "stroke-opacity":
                    style = style with { StrokeOpacity = Opacity(properties, name, style.StrokeOpacity, path) };
                    break;
                case "stroke-width":
                    style = style with { StrokeWidth = Positive(value, name, Diagonal, minimum: 0, path) ?? style.StrokeWidth };
                    break;
                case "stroke-miterlimit":
                    style = style with { MiterLimit = Positive(value, name, 0, minimum: 1, path) ?? style.MiterLimit };
                    break;
                case "stroke-dasharray":
                    style = style with { DashArray = Dashes(value, path) ?? style.DashArray };
                    break;
                case "stroke-dashoffset":
                    if (SvgValueParser.TryLength(value, Diagonal, out var offset))
                    {
                        style = style with { DashOffset = offset };
                    }
                    else
                    {
                        Invalid(path, name, value);
                    }

                    break;
                case "stroke-linecap":
                    style = style with { LineCap = Keyword<SvgLineCap>(value, name, path) ?? style.LineCap };
                    break;
                case "stroke-linejoin":
                    style = style with { LineJoin = Keyword<SvgLineJoin>(value, name, path) ?? style.LineJoin };
                    break;
                case "fill-rule":
                    style = style with { FillRule = Keyword<SvgFillRule>(value, name, path) ?? style.FillRule };
                    break;
                case "visibility":
                    style = style with { Visible = value == "visible" };
                    break;
                case "font-size":
                    style = style with { FontSize = FontSize(value, style.FontSize, path) };
                    break;
                case "font-weight":
                    style = style with { Bold = Bold(value, style.Bold, path) };
                    break;
                case "font-style":
                    style = style with { Italic = value is "italic" or "oblique" };
                    break;
                case "text-anchor":
                    style = style with { Anchor = Keyword<SvgTextAnchor>(value, name, path) ?? style.Anchor };
                    break;
                case "font-family":
                    style = style with { FontFamily = value };
                    break;
                default:
                    if (UnsupportedTextProperties.Contains(name) && value is not ("normal" or "none" or "auto" or "baseline" or "0") && !style.TextEffects.Contains(name))
                    {
                        style = style with { TextEffects = [.. style.TextEffects, name] };
                    }

                    break;
            }
        }

        return style;
    }

    private double FontSize(string value, double parent, string path)
    {
        if (SvgValueParser.TryLength(value, parent, out var size, parent) && size >= 0)
        {
            return size;
        }

        Invalid(path, "font-size", value);
        return parent;
    }

    private bool Bold(string value, bool parent, string path)
    {
        switch (value)
        {
            case "bold" or "bolder":
                return true;
            case "normal" or "lighter":
                return false;
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var weight) && weight is >= 1 and <= 1000)
        {
            return weight >= 600;
        }

        Invalid(path, "font-weight", value);
        return parent;
    }

    /// <summary>The paint of text. A gradient cannot fill text here, so it becomes one color.</summary>
    internal SvgFill? TextFill(SvgStyle style, string path)
    {
        if (style.Stroke.Color is not null || style.Stroke.IsCurrentColor)
        {
            _diagnostics.Warning(SvgDiagnosticCollector.DroppedFeature, path, "A stroke on text is not painted.", "Remove the stroke, or convert the text to paths.");
        }

        if (style.Fill.Gradient is { } gradient)
        {
            _diagnostics.Warning(SvgDiagnosticCollector.DroppedFeature, path, "A gradient cannot fill text; one color is used.", "Use a solid fill, or convert the text to paths.");
            if (style.Fill.Color is null && _gradients.FirstStop(gradient) is { } stop)
            {
                return new SvgFill(stop.Color, stop.Opacity * style.FillOpacity, SvgFillRule.NonZero);
            }
        }

        return Fill(style with { Fill = style.Fill with { Gradient = null } }, []);
    }

    private SvgPaint? Paint(string value, string name, string path)
    {
        if (value.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
        {
            return Reference(value, name, path);
        }

        if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return SvgPaint.None;
        }

        if (value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
        {
            return new SvgPaint(Color: null, IsCurrentColor: true);
        }

        if (SvgValueParser.TryColor(value, out var color))
        {
            return new SvgPaint(color);
        }

        Invalid(path, name, value);
        return null;
    }

    // "url(#id)", optionally followed by a fallback paint.
    private SvgPaint Reference(string value, string name, string path)
    {
        var close = value.IndexOf(')');
        var target = close < 0 ? string.Empty : value[4..close].Trim().Trim('"', '\'');
        var fallbackText = close < 0 ? string.Empty : value[(close + 1)..].Trim();

        // A second reference is not a fallback; following it would recurse as often as the text repeats it.
        var fallback = fallbackText.Length == 0 || fallbackText.StartsWith("url(", StringComparison.OrdinalIgnoreCase)
            ? SvgPaint.None
            : Paint(fallbackText, name, path) ?? SvgPaint.None;
        if (name == "fill" && target.StartsWith('#') && _ids.TryGetValue(target[1..], out var element)
            && IsSvg(element) && SvgGradientResolver.IsGradient(element))
        {
            return fallback with { Gradient = element };
        }

        _diagnostics.Warning(
            SvgDiagnosticCollector.DroppedFeature,
            path,
            $"{name} \"{value}\" is not supported; only fills can use a gradient, and patterns are not supported.",
            "Use a solid color, or fill with a gradient of this document.");
        return fallback;
    }

    internal double Opacity(Dictionary<string, string> properties, string name, double fallback, string path)
    {
        if (!properties.TryGetValue(name, out var value) || value is "inherit" or "")
        {
            return fallback;
        }

        if (SvgValueParser.TryOpacity(value, out var opacity))
        {
            return opacity;
        }

        Invalid(path, name, value);
        return fallback;
    }

    private NodeList<double>? Dashes(string value, string path)
    {
        if (value == "none")
        {
            return [];
        }

        List<double> dashes = [];
        foreach (var part in value.Split([',', ' ', '\t', '\r', '\n'], MaximumDashes + 1, StringSplitOptions.RemoveEmptyEntries))
        {
            if (dashes.Count >= MaximumDashes || !SvgValueParser.TryLength(part, Diagonal, out var length) || length < 0)
            {
                Invalid(path, "stroke-dasharray", value);
                return null;
            }

            dashes.Add(length);
        }

        return [.. dashes];
    }

    private T? Keyword<T>(string value, string name, string path)
        where T : struct, Enum
    {
        // The enum names match the SVG keywords. Numbers would parse too, so letters are required.
        if (value.All(char.IsAsciiLetter) && Enum.TryParse<T>(value, ignoreCase: true, out var result))
        {
            return result;
        }

        Invalid(path, name, value);
        return null;
    }

    private double? Positive(string value, string name, double percentOf, double minimum, string path)
    {
        if (SvgValueParser.TryLength(value, percentOf, out var length) && length >= minimum)
        {
            return length;
        }

        Invalid(path, name, value);
        return null;
    }

    internal double? Length(XElement element, string name, double percentOf, string path)
    {
        var text = ((string?)element.Attribute(name))?.Trim();
        if (text is null or "auto")
        {
            return null;
        }

        if (SvgValueParser.TryLength(text, percentOf, out var value))
        {
            return value;
        }

        Invalid(path, name, text);
        return null;
    }

    // A length that must not be negative, such as a width or radius.
    private double? Size(XElement element, string name, double percentOf, string path)
    {
        var value = Length(element, name, percentOf, path);
        if (value < 0)
        {
            Invalid(path, name, (string)element.Attribute(name)!);
            return 0;
        }

        return value;
    }

    internal void Invalid(string path, string name, string value)
    {
        var shown = value.Length > 40 ? value[..40] + "…" : value;
        _diagnostics.Warning(SvgDiagnosticCollector.InvalidValue, path, $"{name} \"{shown}\" is invalid and ignored.", $"Use a valid {name} value.");
    }

    internal void Dropped(string name, string path) => _diagnostics.Warning(
        SvgDiagnosticCollector.DroppedElement,
        path,
        $"<{name}> is not supported and was dropped.",
        "Convert it to paths and basic shapes before import.");

    // Attributes are read again for every use, so their total length is bounded too.
    internal bool TryCountElement(XElement element, string path, int depth)
    {
        if (_stopped)
        {
            return false;
        }

        _characters += element.Attributes().Sum(static attribute => (long)attribute.Value.Length);
        if (++_elements > MaximumElements || _characters > MaximumCharacters || depth > MaximumDepth)
        {
            Stop(path);
            return false;
        }

        return true;
    }

    // Characters of text count like path segments.
    internal bool TryCountSegments(int count, string path)
    {
        if (_stopped)
        {
            return false;
        }

        _segments += count;
        if (_segments >= MaximumSegments)
        {
            Stop(path);
            return false;
        }

        return true;
    }

    private void Stop(string path)
    {
        _stopped = true;
        _diagnostics.Error(SvgDiagnosticCollector.LimitExceeded, path, "The SVG is too large or too deeply nested; the rest was not read.", "Simplify the drawing or its <use> references.");
    }
}
