using System.Buffers;
using System.Globalization;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Writing;

/// <summary>
/// Builds one Form XObject: its content stream and the resources the stream refers to.
/// </summary>
internal sealed class SvgFormContent
{
    private readonly CosWriter _writer;
    private readonly double _width;
    private readonly double _height;
    private readonly ArrayBufferWriter<byte> _buffer = new();
    private readonly Dictionary<(double Fill, double Stroke), CosName> _opacities = [];
    private readonly CosDictionary _graphicsStates = [];
    private readonly CosDictionary _forms = [];
    private readonly CosDictionary _shadingResources = [];
    private readonly SvgShadings _shadings;
    private int _softMasks;

    private SvgFormContent(CosWriter writer, SvgShadings shadings, double width, double height)
    {
        _writer = writer;
        _shadings = shadings;
        _width = width;
        _height = height;
    }

    /// <summary>
    /// Returns the form for the commands, not yet written. Forms of nested groups are written to the file.
    /// </summary>
    internal static CosStream Build(CosWriter writer, NodeList<SvgCommand> commands, double width, double height) =>
        Build(writer, new SvgShadings(writer), commands, width, height);

    private static CosStream Build(CosWriter writer, SvgShadings shadings, NodeList<SvgCommand> commands, double width, double height)
    {
        var content = new SvgFormContent(writer, shadings, width, height);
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
        form.Dictionary["BBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosReal(_width), new CosReal(_height) };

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

        form.Dictionary["Resources"] = resources;
        return form;
    }

    private void Add(SvgCommand command)
    {
        _buffer.Write("q\n"u8);
        if (command is SvgPathCommand path)
        {
            AddPath(path);
        }
        else
        {
            AddGroup((SvgGroupCommand)command);
        }

        _buffer.Write("Q\n"u8);
    }

    // A transparency group composites its content before the opacity applies.
    private void AddGroup(SvgGroupCommand group)
    {
        var form = Build(_writer, _shadings, group.Commands, _width, _height);
        form.Dictionary["Group"] = new CosDictionary { ["S"] = new CosName("Transparency") };

        var name = new CosName($"G{_forms.Count + 1}");
        _forms[name] = _writer.WriteObject(form);
        SetOpacity(group.Opacity, group.Opacity);
        Name(name);
        _buffer.Write(" Do\n"u8);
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
        _shadingResources[name] = _shadings.Shading(gradient, alpha: false);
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
            ["Shading"] = new CosDictionary { ["Sh1"] = _shadings.Shading(gradient, alpha: true) },
        };

        var name = new CosName($"SM{++_softMasks}");
        _graphicsStates[name] = new CosDictionary
        {
            ["Type"] = new CosName("ExtGState"),
            ["SMask"] = new CosDictionary
            {
                ["Type"] = new CosName("Mask"),
                ["S"] = new CosName("Luminosity"),
                ["G"] = _writer.WriteObject(form),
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
