using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Applies the style layers of a document, from the theme down to a text run.</summary>
internal static class StyleResolver
{
    // PDF allows nothing larger than a page of this size, so no text or spacing needs to be.
    private const double Limit = 14_400;

    internal static ResolvedStyle Heading(Theme? theme, Heading heading, int level, string path, DiagnosticBag diagnostics)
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
        var style = Apply(new ResolvedStyle(), theme?.Text, "/theme/text", diagnostics) with { FontSize = Length.Pt(size) };
        style = Apply(style, themed, $"/theme/heading{level}", diagnostics);
        return Apply(style, heading.Style, path + "/style", diagnostics);
    }

    internal static ResolvedStyle Paragraph(Theme? theme, Paragraph paragraph, string path, DiagnosticBag diagnostics)
    {
        var style = Apply(new ResolvedStyle(), theme?.Text, "/theme/text", diagnostics);
        style = Apply(style, theme?.Paragraph, "/theme/paragraph", diagnostics);
        return Apply(style, paragraph.Style, path + "/style", diagnostics);
    }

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

        return style with { Color = layer.Color ?? style.Color, Align = layer.Align ?? style.Align };
    }

    private static void Report(DiagnosticBag diagnostics, string path, string rule) =>
        diagnostics.Error("SPDF-LAY-003", path, "The value cannot be used.", rule);
}
