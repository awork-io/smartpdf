using System.Buffers;
using System.Globalization;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Writing;

/// <summary>
/// Builds one Form XObject: its content stream and the resources the stream refers to.
/// </summary>
internal sealed class SvgFormContent
{
    // PDF/A allows 28 nested q operators (ISO 19005-2 §6.1.13); deeper groups continue in forms of their own.
    private const int MaximumInlineDepth = 20;

    private readonly SvgWriteContext _context;
    private readonly ArrayBufferWriter<byte> _buffer = new();
    private readonly Dictionary<(double Fill, double Stroke), CosName> _opacities = [];
    private readonly CosDictionary _graphicsStates = [];
    private readonly CosDictionary _forms = [];
    private readonly CosDictionary _shadingResources = [];
    private readonly CosDictionary _fonts = [];
    private int _softMasks;
    private int _depth;

    private SvgFormContent(SvgWriteContext context) => _context = context;

    /// <summary>
    /// Returns the form for the commands, not yet written. Forms of nested groups are written to the file.
    /// </summary>
    internal static CosStream Build(SvgWriteContext context, NodeList<SvgCommand> commands)
    {
        var content = new SvgFormContent(context);
        foreach (var command in commands)
        {
            content.Add(command);
        }

        return content.ToStream();
    }

    private CosStream ToStream()
    {
        var form = new CosStream(_buffer.WrittenSpan.ToArray(), CosStreamCompression.Flate);
        form.Dictionary["Type"] = new CosName("XObject");
        form.Dictionary["Subtype"] = new CosName("Form");
        form.Dictionary["BBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosReal(_context.Width), new CosReal(_context.Height) };

        var resources = new CosDictionary();
        if (_graphicsStates.Count > 0)
        {
            resources["ExtGState"] = _graphicsStates;
        }

        if (_forms.Count > 0)
        {
            resources["XObject"] = _forms;
        }

        if (_shadingResources.Count > 0)
        {
            resources["Shading"] = _shadingResources;
        }

        if (_fonts.Count > 0)
        {
            resources["Font"] = _fonts;
        }

        form.Dictionary["Resources"] = resources;
        return form;
    }

    private void Add(SvgCommand command)
    {
        _buffer.Write("q\n"u8);
        _depth++;
        if (command.Clip is { } clip)
        {
            ClipTo(clip);
        }

        switch (command)
        {
            case SvgPathCommand path:
                AddPath(path);
                break;
            case SvgTextCommand text:
                AddText(text);
                break;
            default:
                AddGroup((SvgGroupCommand)command);
                break;
        }

        _depth--;
        _buffer.Write("Q\n"u8);
    }

    // A transparency group composites its content before the opacity applies.
    private void AddGroup(SvgGroupCommand group)
    {
        var translucent = group.Opacity < 1;
        if (!translucent && _depth < MaximumInlineDepth)
        {
            foreach (var command in group.Commands)
            {
                Add(command);
            }

            return;
        }

        var form = Build(_context, group.Commands);
        if (translucent)
        {
            form.Dictionary["Group"] = new CosDictionary { ["S"] = new CosName("Transparency") };
        }

        var name = new CosName($"G{_forms.Count + 1}");
        _forms[name] = _context.Writer.WriteObject(form);
        SetOpacity(group.Opacity, group.Opacity);
        Name(name);
        _buffer.Write(" Do\n"u8);
    }

    // Each run is flipped upright again: the form has y pointing down, and so would the glyphs.
    private void AddText(SvgTextCommand text)
    {
        Transform(text.Transform);
        foreach (var run in _context.Text.RunsOf(text))
        {
            var (name, reference, font) = _context.Fonts(run.Run.Font);
            _fonts[name] = reference;

            _buffer.Write("q\n"u8);
            SetOpacity(run.Fill.Opacity, 1);
            SetColor("rg"u8, run.Fill.Color);
            Operator("cm"u8, 1, 0, 0, -1, run.X, run.Y);
            var glyphs = new ContentStreamBuilder();
            glyphs.ShowGlyphRun(run.Run, font, name, run.FontSize, 0, 0);
            _buffer.Write(glyphs.ToStream().Data.Span);
            _buffer.Write("Q\n"u8);
        }
    }

    // The clip path stays until the graphics state of the command is restored.
    private void ClipTo(SvgClipPath clip)
    {
        var shapes = clip.Shapes;
        foreach (var shape in shapes)
        {
            // Shapes are added up with the nonzero rule, so all of them must run the same way round.
            Outline(shape, reverse: shapes.Count > 1 && SignedArea(shape) < 0);
        }

        _buffer.Write(shapes is [{ Rule: SvgFillRule.EvenOdd }] ? "W* n\n"u8 : "W n\n"u8);
    }

    // The points are transformed here, because cm is not allowed within a path.
    private void Outline(SvgClipShape shape, bool reverse)
    {
        var transform = shape.Transform;
        List<(SvgPoint Start, List<SvgPathSegment> Segments)> subpaths = [];
        foreach (var segment in shape.Segments)
        {
            var end = transform.Apply(segment.End);
            if (segment.Verb == SvgPathVerb.MoveTo)
            {
                subpaths.Add((end, []));
            }
            else if (segment.Verb != SvgPathVerb.Close && subpaths.Count > 0)
            {
                subpaths[^1].Segments.Add(new SvgPathSegment(segment.Verb, end, transform.Apply(segment.Control1), transform.Apply(segment.Control2)));
            }
        }

        foreach (var (start, segments) in subpaths)
        {
            if (segments.Count == 0)
            {
                continue;
            }

            // A clip path closes every subpath, so both directions cover the same area.
            var first = reverse ? segments[^1].End : start;
            Operator("m"u8, first.X, first.Y);
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[reverse ? segments.Count - 1 - i : i];
                var to = segment.End;
                if (reverse)
                {
                    var index = segments.Count - 1 - i;
                    to = index > 0 ? segments[index - 1].End : start;
                }

                if (segment.Verb == SvgPathVerb.LineTo)
                {
                    Operator("l"u8, to.X, to.Y);
                }
                else
                {
                    var (one, two) = reverse ? (segment.Control2, segment.Control1) : (segment.Control1, segment.Control2);
                    Operator("c"u8, one.X, one.Y, two.X, two.Y, to.X, to.Y);
                }
            }

            _buffer.Write("h\n"u8);
        }
    }

    // Twice the area of the control polygon after the transform; its sign is the direction of the outline.
    private static double SignedArea(SvgClipShape shape)
    {
        var area = 0.0;
        var (start, current) = (default(SvgPoint), default(SvgPoint));
        foreach (var segment in shape.Segments)
        {
            switch (segment.Verb)
            {
                case SvgPathVerb.MoveTo:
                    Edge(current, start);
                    start = current = shape.Transform.Apply(segment.End);
                    break;
                case SvgPathVerb.LineTo:
                    To(shape.Transform.Apply(segment.End));
                    break;
                case SvgPathVerb.CubicTo:
                    To(shape.Transform.Apply(segment.Control1));
                    To(shape.Transform.Apply(segment.Control2));
                    To(shape.Transform.Apply(segment.End));
                    break;
                default:
                    To(start);
                    break;
            }
        }

        Edge(current, start);
        return area;

        void To(SvgPoint point)
        {
            Edge(current, point);
            current = point;
        }

        void Edge(SvgPoint from, SvgPoint to) => area += (from.X * to.Y) - (to.X * from.Y);
    }

    private void AddPath(SvgPathCommand path)
    {
        var (fill, stroke) = (path.Fill, path.Stroke);
        Transform(path.Transform);

        var gradient = fill?.Gradient;
        var fillOpacity = fill?.Opacity ?? 1;
        if (gradient is not null)
        {
            fillOpacity *= SvgShadings.UniformOpacity(gradient.Stops) ?? 1;
        }

        SetOpacity(fillOpacity, stroke?.Opacity ?? 1);
        if (gradient is not null)
        {
            PaintGradient(path, gradient);

            // The fill is done; only an outline may follow.
            fill = null;
            if (stroke is null)
            {
                return;
            }
        }

        if (fill is not null)
        {
            SetColor("rg"u8, fill.Color);
        }

        if (stroke is not null)
        {
            SetColor("RG"u8, stroke.Color);
            Operator("w"u8, stroke.Width);
            Operator("J"u8, (int)stroke.LineCap);
            Operator("j"u8, (int)stroke.LineJoin);

            // PDF's default miter limit is 10, SVG's is 4.
            Operator("M"u8, stroke.MiterLimit);

            // Always set, also for solid lines: a form inherits the dash pattern of whoever paints it.
            Dash(stroke);
        }

        Segments(path);

        var evenOdd = fill?.Rule == SvgFillRule.EvenOdd;
        if (fill is not null && stroke is not null)
        {
            _buffer.Write(evenOdd ? "B*\n"u8 : "B\n"u8);
        }
        else if (fill is not null)
        {
            _buffer.Write(evenOdd ? "f*\n"u8 : "f\n"u8);
        }
        else
        {
            _buffer.Write("S\n"u8);
        }
    }

    // A shading paints everywhere, so the path becomes its clip.
    private void PaintGradient(SvgPathCommand path, SvgGradient gradient)
    {
        _buffer.Write("q\n"u8);
        Segments(path);
        _buffer.Write(path.Fill!.Rule == SvgFillRule.EvenOdd ? "W* n\n"u8 : "W n\n"u8);
        Transform(gradient.Transform);
        if (SvgShadings.UniformOpacity(gradient.Stops) is null)
        {
            Name(SoftMask(gradient));
            _buffer.Write(" gs\n"u8);
        }

        var name = new CosName($"Sh{_shadingResources.Count + 1}");
        _shadingResources[name] = _context.Shadings.Shading(gradient, alpha: false);
        Name(name);
        _buffer.Write(" sh\nQ\n"u8);
    }

    // Shadings have no alpha. Stops of different opacity become a gray shading that masks the colored one.
    private CosName SoftMask(SvgGradient gradient)
    {
        var area = gradient.Area;
        var (x, y) = (area.Width / 100, area.Height / 100);
        var form = new CosStream("/Sh1 sh\n"u8.ToArray(), CosStreamCompression.Flate);
        form.Dictionary["Type"] = new CosName("XObject");
        form.Dictionary["Subtype"] = new CosName("Form");
        form.Dictionary["BBox"] = new CosArray
        {
            new CosReal(area.MinX - x), new CosReal(area.MinY - y), new CosReal(area.MaxX + x), new CosReal(area.MaxY + y),
        };
        form.Dictionary["Group"] = new CosDictionary { ["S"] = new CosName("Transparency"), ["CS"] = new CosName("DeviceGray") };
        form.Dictionary["Resources"] = new CosDictionary
        {
            ["Shading"] = new CosDictionary { ["Sh1"] = _context.Shadings.Shading(gradient, alpha: true) },
        };

        var name = new CosName($"SM{++_softMasks}");
        _graphicsStates[name] = new CosDictionary
        {
            ["Type"] = new CosName("ExtGState"),
            ["SMask"] = new CosDictionary
            {
                ["Type"] = new CosName("Mask"),
                ["S"] = new CosName("Luminosity"),
                ["G"] = _context.Writer.WriteObject(form),
            },
        };
        return name;
    }

    private void Segments(SvgPathCommand path)
    {
        foreach (var segment in path.Segments)
        {
            switch (segment.Verb)
            {
                case SvgPathVerb.MoveTo:
                    Operator("m"u8, segment.End.X, segment.End.Y);
                    break;
                case SvgPathVerb.LineTo:
                    Operator("l"u8, segment.End.X, segment.End.Y);
                    break;
                case SvgPathVerb.CubicTo:
                    Operator(
                        "c"u8,
                        segment.Control1.X,
                        segment.Control1.Y,
                        segment.Control2.X,
                        segment.Control2.Y,
                        segment.End.X,
                        segment.End.Y);
                    break;
                default:
                    _buffer.Write("h\n"u8);
                    break;
            }
        }
    }

    private void Transform(SvgMatrix matrix)
    {
        if (matrix != SvgMatrix.Identity)
        {
            Operator("cm"u8, matrix.A, matrix.B, matrix.C, matrix.D, matrix.E, matrix.F);
        }
    }

    private void SetOpacity(double fill, double stroke)
    {
        var key = (Fill: Math.Round(fill, 4), Stroke: Math.Round(stroke, 4));
        if (key == (1, 1))
        {
            return;
        }

        if (!_opacities.TryGetValue(key, out var name))
        {
            name = new CosName($"GS{_opacities.Count + 1}");
            _opacities.Add(key, name);
            _graphicsStates[name] = new CosDictionary
            {
                ["Type"] = new CosName("ExtGState"),
                ["ca"] = new CosReal(key.Fill),
                ["CA"] = new CosReal(key.Stroke),
            };
        }

        Name(name);
        _buffer.Write(" gs\n"u8);
    }

    private void Dash(SvgStroke stroke)
    {
        _buffer.Write("["u8);
        foreach (var length in stroke.DashArray)
        {
            Number(length);
            _buffer.Write(" "u8);
        }

        _buffer.Write("] "u8);
        Number(stroke.DashOffset);
        _buffer.Write(" d\n"u8);
    }

    private void SetColor(ReadOnlySpan<byte> operation, Color color) =>
        Operator(operation, color.R / 255.0, color.G / 255.0, color.B / 255.0);

    private void Operator(ReadOnlySpan<byte> operation, params ReadOnlySpan<double> operands)
    {
        foreach (var operand in operands)
        {
            Number(operand);
            _buffer.Write(" "u8);
        }

        _buffer.Write(operation);
        _buffer.Write("\n"u8);
    }

    // The names are GS1, G1, Sh1 and so on, which need no escaping.
    private void Name(CosName name)
    {
        _buffer.Write("/"u8);
        _buffer.Write(name.Bytes);
    }

    // PDF has no exponent notation. The parser keeps values finite and bounded.
    private void Number(double value)
    {
        var rounded = Math.Round(value, 8);
        var span = _buffer.GetSpan(64);
        (rounded == 0 ? 0 : rounded).TryFormat(span, out var written, "0.########", CultureInfo.InvariantCulture);
        _buffer.Advance(written);
    }
}
