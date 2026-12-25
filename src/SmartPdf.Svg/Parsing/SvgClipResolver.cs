using System.Xml.Linq;

namespace SmartPdf.Svg.Parsing;

/// <summary>Reads <c>clipPath</c> elements and applies them to what an element paints (SVG 1.1 §14.3).</summary>
/// <param name="parser">The parse the elements belong to.</param>
/// <param name="diagnostics">Where problems are reported.</param>
internal sealed class SvgClipResolver(SvgParser parser, SvgDiagnosticCollector diagnostics)
{
    private readonly Dictionary<XElement, SvgClipDefinition?> _definitions = [];

    /// <summary>
    /// The clip path that the <c>clip-path</c> property names, or <see langword="null"/> when nothing is clipped. A
    /// reference that cannot be used is reported and ignored, as CSS Masking requires.
    /// </summary>
    internal SvgClipDefinition? Find(Dictionary<string, string> properties, string path)
    {
        if (!properties.TryGetValue("clip-path", out var value) || value is "none" or "inherit" or "")
        {
            return null;
        }

        if (!value.StartsWith("url(", StringComparison.OrdinalIgnoreCase) || !value.EndsWith(')'))
        {
            diagnostics.Warning(
                SvgDiagnosticCollector.DroppedFeature,
                path,
                $"clip-path \"{Shown(value)}\" is not supported; the element is drawn without it.",
                "Use url(#id) of a <clipPath>.");
            return null;
        }

        var target = value[4..^1].Trim().Trim('"', '\'');
        if (!target.StartsWith('#') || parser.ElementById(target[1..]) is not { Name.LocalName: "clipPath" } element)
        {
            diagnostics.Warning(
                SvgDiagnosticCollector.BrokenReference,
                path,
                $"clip-path cannot find a <clipPath> \"{Shown(target)}\"; the element is drawn without it.",
                "Reference a <clipPath> of this document as \"url(#id)\".");
            return null;
        }

        if (!_definitions.TryGetValue(element, out var definition))
        {
            definition = Read(element, $"/svg//clipPath[@id='{Shown(target[1..])}']");
            _definitions.Add(element, definition);
        }

        return definition;
    }

    /// <summary>Limits the commands of an element to the clip path.</summary>
    /// <param name="definition">The clip path.</param>
    /// <param name="space">The transform from the coordinates of the element to the viewport.</param>
    /// <param name="frame">The bounding box of the element, for <c>objectBoundingBox</c> units.</param>
    /// <param name="commands">What the element paints.</param>
    /// <param name="path">The place of the element.</param>
    /// <returns>Nothing when the clip path leaves nothing visible.</returns>
    internal List<SvgCommand> Apply(
        SvgClipDefinition definition, SvgMatrix space, SvgBoundsFrame? frame, List<SvgCommand> commands, string path)
    {
        if (commands.Count == 0)
        {
            return commands;
        }

        if (definition.BoundingBox)
        {
            if (frame is null || frame.HasText)
            {
                diagnostics.Warning(
                    SvgDiagnosticCollector.DroppedFeature,
                    path,
                    "An objectBoundingBox clip path on text is not supported; the element is drawn without it.",
                    "Use clipPathUnits=\"userSpaceOnUse\".");
                return commands;
            }

            // A box without width or height leaves no room.
            var box = frame.Bounds;
            if (!(box.Width > 0 && box.Height > 0))
            {
                return [];
            }

            space = space.Multiply(new SvgMatrix(box.Width, 0, 0, box.Height, box.MinX, box.MinY));
        }

        var shapes = Place(definition, space.Multiply(definition.Transform), path);
        if (shapes.Count == 0 || !parser.TryCountSegments(shapes.Sum(static shape => shape.Segments.Count), path))
        {
            return [];
        }

        // One PDF clip path has one rule. Shapes are added up with the nonzero rule.
        if (shapes.Count > 1 && shapes.Exists(static shape => shape.Rule == SvgFillRule.EvenOdd))
        {
            diagnostics.Warning(
                SvgDiagnosticCollector.DroppedFeature,
                path,
                "clip-rule evenodd is not supported in a clip path of several shapes; nonzero is used.",
                "Join the shapes into one <path>.");
            shapes = [.. shapes.Select(static shape => new SvgClipShape(shape.Segments, shape.Transform, SvgFillRule.NonZero))];
        }

        var clip = new SvgClipPath([.. shapes]);
        return commands is [{ Clip: null } single] ? [single with { Clip = clip }] : [new SvgGroupCommand(path, 1, [.. commands]) { Clip = clip }];
    }

    // The shapes in viewport coordinates, without those that enclose nothing.
    private List<SvgClipShape> Place(SvgClipDefinition definition, SvgMatrix space, string path)
    {
        List<SvgClipShape> shapes = [];
        foreach (var shape in definition.Shapes)
        {
            var transform = space.Multiply(shape.Transform);
            var determinant = (transform.A * transform.D) - (transform.B * transform.C);
            if (!(Math.Abs(determinant) >= 1e-12))
            {
                continue;
            }

            var bounds = SvgBounds.Of(shape.Segments, transform);
            if (!IsInRange(bounds.MinX) || !IsInRange(bounds.MinY) || !IsInRange(bounds.MaxX) || !IsInRange(bounds.MaxY))
            {
                diagnostics.Warning(SvgDiagnosticCollector.InvalidValue, path, "The clip path is out of range.", "Use smaller coordinates and scales.");
                continue;
            }

            shapes.Add(new SvgClipShape(shape.Segments, transform, shape.Rule));
        }

        return shapes;

        static bool IsInRange(double value) => Math.Abs(value) <= SvgNumberScanner.Limit;
    }

    // Null when the clip path holds only what is not supported: clipping everything away would lose the drawing.
    private SvgClipDefinition? Read(XElement element, string path)
    {
        var boundingBox = false;
        var units = ((string?)element.Attribute("clipPathUnits"))?.Trim();
        if (units == "objectBoundingBox")
        {
            boundingBox = true;
        }
        else if (units is not (null or "userSpaceOnUse"))
        {
            parser.Invalid(path, "clipPathUnits", units);
        }

        var transform = Transform(element, path);
        ReportNested(element, path);

        List<SvgClipShape> shapes = [];
        var unsupported = false;
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var child in element.Elements().Where(SvgParser.IsSvg))
        {
            var name = child.Name.LocalName;
            var index = counts.GetValueOrDefault(name) + 1;
            counts[name] = index;
            var childPath = $"{path}/{name}[{index}]";
            if (name is "title" or "desc" or "metadata")
            {
                continue;
            }

            if (name != "use" && !IsShape(name))
            {
                parser.Dropped(name, childPath);
                unsupported = true;
                continue;
            }

            if (!parser.TryCountElement(child, childPath, depth: 1))
            {
                break;
            }

            var properties = parser.Properties(child, childPath);
            if (IsHidden(properties))
            {
                continue;
            }

            ReportNested(child, childPath);
            var own = Transform(child, childPath);
            var shape = child;
            if (name == "use")
            {
                // A use element may only name a shape here (SVG 1.1 §14.3.5); its x and y shift it.
                var href = SvgParser.Href(child);
                var target = href is ['#', .. var id] ? parser.ElementById(id) : null;
                if (target is null || !IsShape(target.Name.LocalName))
                {
                    diagnostics.Warning(
                        SvgDiagnosticCollector.BrokenReference,
                        childPath,
                        $"<use> in a clip path cannot find a shape \"{Shown(href ?? string.Empty)}\".",
                        "Reference a shape of this document as \"#id\".");
                    unsupported = true;
                    continue;
                }

                if (!parser.TryCountElement(target, childPath, depth: 2))
                {
                    break;
                }

                if (IsHidden(parser.Properties(target, childPath)))
                {
                    continue;
                }

                ReportNested(target, childPath);
                var x = parser.Length(child, "x", boundingBox ? 1 : parser.ViewWidth, childPath) ?? 0;
                var y = parser.Length(child, "y", boundingBox ? 1 : parser.ViewHeight, childPath) ?? 0;
                own = own.Multiply(new SvgMatrix(1, 0, 0, 1, x, y)).Multiply(Transform(target, childPath));
                shape = target;
            }

            var outline = parser.Outline(shape, childPath, boundingBox);
            if (outline is { DrawsSomething: true, IsInRange: true })
            {
                var rule = shape != child && Declared(shape, "clip-rule") is { } declared and not "inherit" ? declared : Rule(child);
                shapes.Add(new SvgClipShape([.. outline.Segments], own, rule == "evenodd" ? SvgFillRule.EvenOdd : SvgFillRule.NonZero));
            }
        }

        return shapes.Count == 0 && unsupported ? null : new SvgClipDefinition(boundingBox, transform, shapes);
    }

    private static bool IsShape(string name) => name is "rect" or "circle" or "ellipse" or "polygon" or "polyline" or "path" or "line";

    private static bool IsHidden(Dictionary<string, string> properties) =>
        properties.GetValueOrDefault("display") == "none" || properties.GetValueOrDefault("visibility") is "hidden" or "collapse";

    private void ReportNested(XElement element, string path)
    {
        if (Declared(element, "clip-path") is { } value and not "none")
        {
            diagnostics.Warning(
                SvgDiagnosticCollector.DroppedFeature,
                path,
                $"A clip path inside a clip path (\"{Shown(value)}\") is not supported and is ignored.",
                "Intersect the shapes before import.");
        }
    }

    private SvgMatrix Transform(XElement element, string path)
    {
        if ((string?)element.Attribute("transform") is not { } text)
        {
            return SvgMatrix.Identity;
        }

        if (SvgTransformParser.TryParse(text, out var matrix))
        {
            return matrix;
        }

        parser.Invalid(path, "transform", text);
        return SvgMatrix.Identity;
    }

    // clip-rule is inherited from the ancestors of the clip path, not from the element that uses it.
    private static string? Rule(XElement element) =>
        element.AncestorsAndSelf().Select(static ancestor => Declared(ancestor, "clip-rule")).FirstOrDefault(static value => value is not (null or "inherit"));

    // The value of one property, without reporting what else the element declares.
    private static string? Declared(XElement element, string name)
    {
        var value = ((string?)element.Attribute(name))?.Trim();
        foreach (var declaration in ((string?)element.Attribute("style") ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = declaration.IndexOf(':');
            if (colon > 0 && declaration[..colon].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                value = declaration[(colon + 1)..].Replace("!important", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
            }
        }

        return value;
    }

    private static string Shown(string value) => value.Length > 40 ? value[..40] + "…" : value;
}
