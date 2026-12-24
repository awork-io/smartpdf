using System.Globalization;
using SmartPdf.Core.Document;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Gives form fields their size and lays out the text of their appearance.</summary>
internal sealed class FieldMeasurer(BlockMeasurer measurer, DiagnosticBag diagnostics)
{
    private const double PaddingX = 3;
    private const double PaddingY = 2;
    private const double LabelGap = 2;
    private const double CheckBoxGap = 6;
    private const int MultilineLines = 4;

    // The width a field asks for in an automatic table column when it has none of its own.
    private const double PreferredWidth = 150;
    private const double MinimumWidth = 40;

    private static readonly Color PlaceholderColor = Color.Rgb(107, 114, 128);

    internal MeasuredField? Field(BlockNode node, string path, double width)
    {
        var style = measurer.ParagraphStyle(new Paragraph([]), path);
        return node switch
        {
            TextField field => Text(field, path, width, style),
            Dropdown field => Choice(field, path, width, style),
            CheckBox field => CheckBox(field, path, width, style),
            _ => null,
        };
    }

    /// <summary>The widths a field needs in an automatic table column or a row.</summary>
    internal (double Minimum, double Maximum) Widths(BlockNode node, string path)
    {
        var style = measurer.ParagraphStyle(new Paragraph([]), path);
        var (text, fixedWidth) = node switch
        {
            TextField field => (field.Label, field.Width),
            Dropdown field => (field.Label, field.Width),
            CheckBox field => (field.Label, null),
            _ => (null, (Length?)null),
        };
        var label = (Minimum: 0.0, Maximum: 0.0);
        if (!string.IsNullOrEmpty(text))
        {
            var spans = measurer.Span(text, style, path + "/label");
            label = spans.Count == 0 ? label : measurer.Wrapper(spans).Widths();
        }

        if (node is CheckBox box)
        {
            var side = Side(box, style, path);
            var gap = label.Maximum > 0 ? CheckBoxGap : 0;
            return (side + gap + label.Minimum, side + gap + label.Maximum);
        }

        if (fixedWidth is { } given)
        {
            var points = measurer.Size(given, path + "/width");
            return (points, points);
        }

        return (Math.Max(label.Minimum, MinimumWidth), Math.Max(label.Maximum, PreferredWidth));
    }

    private MeasuredField? Text(TextField field, string path, double width, ResolvedStyle style)
    {
        var placeholder = string.IsNullOrEmpty(field.Value) && !string.IsNullOrEmpty(field.Placeholder);
        var shown = (placeholder ? field.Placeholder : field.Value) ?? string.Empty;
        if (!field.Multiline)
        {
            // A single-line value with line breaks is reported by preflight; it is drawn on one line.
            shown = shown.ReplaceLineEndings(" ");
        }

        return Boxed(field, "textField", field.Label, shown, style, path, width, field.Width, field.Height, field.Multiline, arrow: 0, placeholder);
    }

    private MeasuredField? Choice(Dropdown field, string path, double width, ResolvedStyle style)
    {
        var block = Boxed(
            field, "dropdown", field.Label, (field.Selected ?? string.Empty).ReplaceLineEndings(" "), style, path, width,
            field.Width, field.Height, multiline: false, AppearanceBuilder.ArrowWidth, isPlaceholder: false);
        if (block?.Font is { } font)
        {
            // A reader can pick any option, so the font must have the glyphs of all of them.
            var options = field.Options ?? [];
            for (var i = 0; i < options.Count; i++)
            {
                if ((options[i] ?? string.Empty).EnumerateRunes().Any(r => !System.Text.Rune.IsControl(r) && font.GetGlyphId(r.Value) == 0))
                {
                    diagnostics.Warning(
                        "SPDF-FNT-005", string.Create(CultureInfo.InvariantCulture, $"{path}/options/{i}"),
                        "The font has no glyph for some characters.", "Use a font that covers them.");
                }
            }
        }

        return block;
    }

    // A text field or dropdown: the label above a box with the text.
    private MeasuredField? Boxed(
        BlockNode node,
        string kind,
        string? labelText,
        string value,
        ResolvedStyle style,
        string path,
        double width,
        Length? requestedWidth,
        Length? requestedHeight,
        bool multiline,
        double arrow,
        bool isPlaceholder)
    {
        if (measurer.Font(style, path) is not { } font)
        {
            return null;
        }

        var label = Label(labelText, style, path, width);
        var top = label is null ? 0 : label.Height + LabelGap;

        var lineHeight = style.FontSize.Points * style.LineHeight;
        var boxWidth = requestedWidth is { } w ? measurer.Size(w, path + "/width") : width;
        var boxHeight = requestedHeight is { } h
            ? measurer.Size(h, path + "/height")
            : (lineHeight * (multiline ? MultilineLines : 1)) + (2 * PaddingY);
        var inner = Math.Max(0, boxWidth - (2 * PaddingX) - arrow);
        var overflow = boxWidth > width + MeasuredBlock.Tolerance;

        var text = new List<SpanFragment>();
        // Only the placeholder is gray; the label and what a reader types keep the style's color.
        var shownStyle = isPlaceholder ? style with { Color = PlaceholderColor } : style;
        var spans = value.Length == 0 ? [] : measurer.Span(value, shownStyle, path);
        if (spans.Count > 0)
        {
            var wrapper = measurer.Wrapper(spans);
            var natural = multiline ? 0 : wrapper.Widths().Maximum;
            var justified = style.Align == TextAlign.Justify;
            var lines = wrapper.Wrap(Math.Max(inner, natural), justified ? style with { Align = TextAlign.Start } : style, out var tooWide);
            var height = lines.Sum(static l => l.Height);

            // A single line sits in the middle; several start at the top.
            var y = multiline ? PaddingY : (boxHeight - height) / 2;
            overflow |= tooWide || natural > inner + MeasuredBlock.Tolerance
                || height > boxHeight - (multiline ? 2 * PaddingY : 0) + MeasuredBlock.Tolerance;
            foreach (var line in lines)
            {
                text.AddRange(line.Spans.Select(s => s with { X = PaddingX + s.X, Baseline = y + s.Baseline }));
                y += line.Height;
            }
        }

        return new MeasuredField
        {
            Path = path,
            Kind = kind,
            Width = width,
            Overflow = overflow,
            Node = node,
            Label = label,
            Field = new LayoutRect { X = 0, Y = top, Width = boxWidth, Height = boxHeight },
            Style = style,
            Font = font,
            Text = text,
            IsPlaceholder = isPlaceholder,
        };
    }

    private MeasuredField CheckBox(CheckBox field, string path, double width, ResolvedStyle style)
    {
        var side = Side(field, style, path);
        var label = Label(field.Label, style, path, Math.Max(0, width - side - CheckBoxGap));

        // The shorter of box and first line is centred on the other.
        var lineHeight = label is { Lines.Count: > 0 } ? label.Lines[0].Height : side;
        return new MeasuredField
        {
            Path = path,
            Kind = "checkBox",
            Width = width,
            Overflow = side > width + MeasuredBlock.Tolerance,
            Node = field,
            Label = label,
            LabelOffset = (side + CheckBoxGap, Math.Max(0, (side - lineHeight) / 2)),
            Field = new LayoutRect { X = 0, Y = Math.Max(0, (lineHeight - side) / 2), Width = side, Height = side },
            Style = style,
        };
    }

    private double Side(CheckBox field, ResolvedStyle style, string path) =>
        field.Size is { } size ? measurer.Size(size, path + "/size") : style.FontSize.Points;

    // The label is a paragraph of its own, before the field in reading order.
    private MeasuredText? Label(string? text, ResolvedStyle style, string path, double width)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var spans = measurer.Span(text, style, path + "/label");
        return measurer.Wrapped("label", StructureRole.P, spans, style, path, width) with
        {
            Tag = new StructureTag(path + "#label", path, StructureRole.P),
        };
    }
}
