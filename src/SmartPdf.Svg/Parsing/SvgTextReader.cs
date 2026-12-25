using System.Text;
using System.Xml.Linq;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Parsing;

/// <summary>Reads one <c>text</c> element with its <c>tspan</c> elements into spans of characters.</summary>
/// <param name="parser">The parse the element belongs to.</param>
/// <param name="diagnostics">Where problems are reported.</param>
internal sealed class SvgTextReader(SvgParser parser, SvgDiagnosticCollector diagnostics)
{
    private readonly List<SvgTextSpan> _spans = [];

    // Whether the white space of each span was collapsed, so that it may be trimmed.
    private readonly List<bool> _collapsed = [];

    // The positions that the next character takes.
    private double? _x;
    private double? _y;
    private double _dx;
    private double _dy;

    // Spans ever added; trimming can remove one again.
    private int _added;

    // White space at the start is removed.
    private bool _afterSpace = true;

    /// <summary>Returns the spans of a <c>text</c> element; empty when there is nothing to show.</summary>
    /// <param name="element">The <c>text</c> element.</param>
    /// <param name="style">Its style, resolved.</param>
    /// <param name="path">Its place.</param>
    /// <param name="depth">How deeply it is nested.</param>
    internal NodeList<SvgTextSpan> Read(XElement element, SvgStyle style, string path, int depth)
    {
        Walk(element, style, 1, preserve: false, path, depth);
        TrimEnd(_spans.Count - 1);
        return [.. _spans];
    }

    private void Walk(XElement element, SvgStyle style, double opacity, bool preserve, string path, int depth)
    {
        var (x, y, dx, dy, count) = (_x, _y, _dx, _dy, _added);
        _x = Position(element, "x", parser.ViewWidth, style, path) ?? _x;
        _y = Position(element, "y", parser.ViewHeight, style, path) ?? _y;
        _dx = Position(element, "dx", parser.ViewWidth, style, path) ?? _dx;
        _dy = Position(element, "dy", parser.ViewHeight, style, path) ?? _dy;
        preserve = (string?)element.Attribute(XNamespace.Xml + "space") is { } space ? space == "preserve" : preserve;

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var node in element.Nodes())
        {
            if (node is XText text)
            {
                Add(text.Value, style, opacity, preserve, path);
            }
            else if (node is XElement child && SvgParser.IsSvg(child))
            {
                var name = child.Name.LocalName;
                var index = counts.GetValueOrDefault(name) + 1;
                counts[name] = index;
                if (name is "tspan" or "a")
                {
                    Child(child, style, opacity, preserve, $"{path}/{name}[{index}]", depth + 1);
                }
                else if (name is not ("title" or "desc" or "metadata"))
                {
                    parser.Dropped(name, $"{path}/{name}[{index}]");
                }
            }
        }

        // The position of an element without characters moves nothing.
        if (_added == count)
        {
            (_x, _y, _dx, _dy) = (x, y, dx, dy);
        }
    }

    private void Child(XElement element, SvgStyle parent, double opacity, bool preserve, string path, int depth)
    {
        if (!parser.TryCountElement(element, path, depth))
        {
            return;
        }

        var properties = parser.Properties(element, path);
        if (properties.GetValueOrDefault("display") == "none")
        {
            return;
        }

        foreach (var name in (ReadOnlySpan<string>)["transform", "clip-path"])
        {
            if (properties.TryGetValue(name, out var value) && value is not ("none" or ""))
            {
                diagnostics.Warning(SvgDiagnosticCollector.DroppedFeature, path, $"{name} is not supported on <tspan> and is ignored.", "Set it on the <text> element.");
            }
        }

        var style = parser.Resolve(parent, properties, path);
        Walk(element, style, opacity * parser.Opacity(properties, "opacity", 1, path), preserve, path, depth);
    }

    private void Add(string value, SvgStyle style, double opacity, bool preserve, string path)
    {
        if (!parser.TryCountSegments(value.Length, path))
        {
            return;
        }

        var text = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            var space = character is ' ' or '\t' or '\r' or '\n';
            if (!space)
            {
                text.Append(character);
            }
            else if (preserve || !_afterSpace)
            {
                text.Append(' ');
            }

            _afterSpace = space && !preserve;
        }

        if (text.Length == 0)
        {
            return;
        }

        // A new absolute position ends a piece of text; the space before it would move a centered or right-aligned one.
        if (_x is not null || _y is not null)
        {
            TrimEnd(_spans.Count - 1);
        }

        foreach (var effect in style.TextEffects)
        {
            diagnostics.Warning(SvgDiagnosticCollector.DroppedFeature, path, $"{effect} is not supported on text and is ignored.", $"Remove {effect}, or convert the text to paths.");
        }

        if (style.FontFamily is { } family)
        {
            diagnostics.Warning(
                SvgDiagnosticCollector.DroppedFeature,
                path,
                $"font-family \"{(family.Length > 40 ? family[..40] + "…" : family)}\" is ignored; text takes the document's font.",
                "Remove font-family, or convert the text to paths to keep its typeface.");
        }

        var fill = style.Visible && style.FontSize > 0 ? parser.TextFill(style, path) : null;
        if (fill is not null && opacity < 1)
        {
            fill = fill with { Opacity = fill.Opacity * opacity };
        }

        _spans.Add(new SvgTextSpan(text.ToString(), _x, _y, _dx, _dy, style.FontSize, style.Bold, style.Italic, style.Anchor, fill));
        _collapsed.Add(!preserve);
        _added++;
        (_x, _y, _dx, _dy) = (null, null, 0, 0);
    }

    // Collapsed white space leaves at most one space at the end.
    private void TrimEnd(int index)
    {
        if (index < 0 || !_collapsed[index] || !_spans[index].Text.EndsWith(' '))
        {
            return;
        }

        var span = _spans[index];
        if (span.Text.Length == 1 && span.X is null && span.Y is null && span.Dx == 0 && span.Dy == 0)
        {
            _spans.RemoveAt(index);
            _collapsed.RemoveAt(index);
        }
        else
        {
            _spans[index] = span with { Text = span.Text[..^1] };
        }
    }

    // SVG also allows one position per character; only the first one is used.
    private double? Position(XElement element, string name, double percentOf, SvgStyle style, string path)
    {
        if ((string?)element.Attribute(name) is not { } value)
        {
            return null;
        }

        var parts = value.Split([',', ' ', '\t', '\r', '\n'], 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return null;
        }

        if (!SvgValueParser.TryLength(parts[0], percentOf, out var length, style.FontSize))
        {
            parser.Invalid(path, name, value);
            return null;
        }

        if (parts.Length > 1)
        {
            diagnostics.Warning(
                SvgDiagnosticCollector.DroppedFeature,
                path,
                $"{name} has one position per character, which is not supported; the first one is used.",
                "Position pieces of text with <tspan>.");
        }

        return length;
    }
}
