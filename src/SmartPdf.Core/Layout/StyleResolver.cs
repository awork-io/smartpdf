using SmartPdf.Core.Json;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Applies the style layers of a document, from the theme down to a text run.</summary>
internal static class StyleResolver
{
    private static readonly Color LinkColor = Color.Rgb(11, 87, 208);

    // PDF allows nothing larger than a page of this size, so no text or spacing needs to be.
    private const double Limit = 14_400;

    internal static ResolvedStyle Heading(
        Theme? theme,
        Heading heading,
        int level,
        string path,
        IReadOnlyList<TextLayer> inherited,
        DiagnosticBag diagnostics)
    {
        var (size, themed) = level switch
        {
            1 => (24, theme?.Heading1),
            2 => (18, theme?.Heading2),
            3 => (14, theme?.Heading3),
            4 => (12, theme?.Heading4),
            5 => (11, theme?.Heading5),
            _ => (10, theme?.Heading6),
        };
        var style = Apply(new ResolvedStyle { Weight = FontWeight.Bold }, theme?.Text, "/theme/text", diagnostics) with { FontSize = Length.Pt(size) };
        style = Apply(style, themed, $"/theme/heading{level}", diagnostics);
        style = Inherit(style, inherited, diagnostics);
        style = Named(style, theme, heading.StyleName, path, diagnostics);
        return Apply(style, heading.Style, path + "/style", diagnostics);
    }

    internal static ResolvedStyle Paragraph(
        Theme? theme,
        Paragraph paragraph,
        string path,
        IReadOnlyList<TextLayer> inherited,
        DiagnosticBag diagnostics)
    {
        var style = Apply(new ResolvedStyle(), theme?.Text, "/theme/text", diagnostics);
        style = Apply(style, theme?.Paragraph, "/theme/paragraph", diagnostics);
        style = Inherit(style, inherited, diagnostics);
        style = Named(style, theme, paragraph.StyleName, path, diagnostics);
        return Apply(style, paragraph.Style, path + "/style", diagnostics);
    }

    internal static ResolvedStyle Strong(ResolvedStyle inherited, Theme? theme, DiagnosticBag diagnostics) =>
        Apply(inherited with { Weight = FontWeight.Bold }, theme?.Strong, "/theme/strong", diagnostics);

    internal static ResolvedStyle Emphasis(ResolvedStyle inherited, Theme? theme, DiagnosticBag diagnostics) =>
        Apply(inherited with { FontStyle = FontStyle.Italic }, theme?.Emphasis, "/theme/emphasis", diagnostics);

    /// <summary>Applies the style that the node at <paramref name="path"/> names, if it names one.</summary>
    internal static ResolvedStyle Named(ResolvedStyle inherited, Theme? theme, string? name, string path, DiagnosticBag diagnostics)
    {
        if (name is null)
        {
            return inherited;
        }

        if (theme is null || !theme.Styles.TryGetValue(name, out var style))
        {
            diagnostics.Error(
                "SPDF-STY-001", path + "/styleName", $"There is no style named '{name}'.",
                "Add it to Theme.Styles or remove the style name.", "API-002/R3");
            return inherited;
        }

        return Apply(inherited, style, "/theme/styles/" + JsonPointer.Escape(name), diagnostics);
    }

    internal static ResolvedStyle Link(ResolvedStyle inherited, Theme? theme, DiagnosticBag diagnostics) =>
        Apply(inherited with { Color = LinkColor }, theme?.Link, "/theme/link", diagnostics);

    internal static ResolvedStyle Apply(ResolvedStyle inherited, TextStyle? layer, string path, DiagnosticBag diagnostics)
    {
        if (layer is null)
        {
            return inherited;
        }

        var style = inherited;
        if (layer.FontFamily is { } family)
        {
            style = style with { FontFamily = family, FontFamilyPath = path + "/fontFamily" };
        }

        if (layer.FontSize is { } size)
        {
            if (size.Points is > 0 and <= Limit)
            {
                style = style with { FontSize = size };
            }
            else
            {
                Report(diagnostics, path + "/fontSize", "A font size is a positive length.");
            }
        }

        if (layer.LineHeight is { } lineHeight)
        {
            if (lineHeight is > 0 and <= 100)
            {
                style = style with { LineHeight = lineHeight };
            }
            else
            {
                Report(diagnostics, path + "/lineHeight", "A line height is a positive multiple of the font size.");
            }
        }

        if (layer.LetterSpacing is { } spacing)
        {
            if (spacing.Points is >= -Limit and <= Limit)
            {
                style = style with { LetterSpacing = spacing };
            }
            else
            {
                Report(diagnostics, path + "/letterSpacing", "Letter spacing is a finite length.");
            }
        }

        return style with
        {
            Weight = layer.Weight ?? style.Weight,
            FontStyle = layer.FontStyle ?? style.FontStyle,
            Underline = layer.Underline ?? style.Underline,
            Color = layer.Color ?? style.Color,
            Align = layer.Align ?? style.Align,
        };
    }

    // The styles of enclosing tables and lists, outermost first.
    private static ResolvedStyle Inherit(ResolvedStyle style, IReadOnlyList<TextLayer> layers, DiagnosticBag diagnostics) =>
        layers.Aggregate(style, (current, layer) => Apply(current, layer.Style, layer.Path, diagnostics));

    private static void Report(DiagnosticBag diagnostics, string path, string rule) =>
        diagnostics.Error("SPDF-LAY-003", path, "The value cannot be used.", rule);
}
