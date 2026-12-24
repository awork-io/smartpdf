using System.Globalization;
using SmartPdf.Core.Document;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Gives every block its size for a given width.</summary>
internal sealed class BlockMeasurer(PdfDocument document, RenderOptions options, ResourceLibrary resources, DiagnosticBag diagnostics)
{
    // PDF allows nothing larger than a page of this size.
    internal const double Limit = 14_400;

    private const int MaximumDepth = 64;

    // CSS pixels: 96 per inch.
    private const double PointsPerPixel = 0.75;

    private static readonly Color DividerColor = Color.Rgb(191, 191, 191);

    /// <summary>The value of <see cref="PageCount"/> nodes.</summary>
    internal int TotalPages { get; set; } = 1;

    /// <summary>The page of header and footer fields; <see langword="null"/> while measuring the body.</summary>
    internal int? RepeatedPage { get; set; }

    /// <summary>The page each page number in the body was on in the previous pass.</summary>
    internal IReadOnlyDictionary<string, int> BodyPageNumbers { get; set; } = new Dictionary<string, int>();

    internal bool UsedPageCount { get; private set; }

    /// <summary>Measures sibling blocks; missing and unusable ones are left out.</summary>
    internal List<MeasuredBlock> Blocks(NodeList<BlockNode>? nodes, string path, double width, double maxHeight, int depth)
    {
        // C# callers can pass null where the types forbid it.
        nodes ??= [];
        var blocks = new List<MeasuredBlock>(nodes.Count);
        for (var i = 0; i < nodes.Count; i++)
        {
            if (Block(nodes[i], string.Create(CultureInfo.InvariantCulture, $"{path}/{i}"), width, maxHeight, depth) is { } block)
            {
                blocks.Add(block);
            }
        }

        return blocks;
    }

    internal MeasuredBlock? Block(BlockNode? node, string path, double width, double maxHeight, int depth)
    {
        if (node is null || depth > MaximumDepth)
        {
            diagnostics.Error(
                "SPDF-LAY-006", path, node is null ? "A node is missing." : "The node is nested too deeply.",
                node is null ? "Remove the empty entry." : "Nest at most 64 levels.");
            return null;
        }

        MeasuredBlock? block = node switch
        {
            Heading heading => Heading(heading, path, width),
            Paragraph paragraph => Text(
                "paragraph", StructureRole.P, paragraph.Inlines, StyleResolver.Paragraph(document.Theme, paragraph, path, diagnostics), path, width),
            Row row => Row(row, path, width, maxHeight, depth),
            Column column => new MeasuredStack
            {
                Path = path,
                Kind = "column",
                Width = width,
                Gap = Size(column.Gap, path + "/gap"),
                Children = Blocks(column.Children, path + "/children", width, maxHeight, depth + 1),
            },
            Box box => Box(box, path, width, maxHeight, depth),
            Spacer spacer => new MeasuredSpacer { Path = path, Kind = "spacer", Width = width, Size = Size(spacer.Size, path + "/size") },
            Divider divider => new MeasuredDivider
            {
                Path = path,
                Kind = "divider",
                Width = width,
                Thickness = divider.Thickness is { } thickness ? Size(thickness, path + "/thickness") : 1,
                Color = divider.Color ?? DividerColor,
            },
            Image image => Image(image, path, width, maxHeight),
            _ => null,
        };

        return block is null
            ? null
            : block with { KeepTogether = node.KeepTogether, KeepWithNext = node.KeepWithNext, BreakBefore = node.BreakBefore };
    }

    /// <summary>A length that must not be negative; an unusable one is reported and becomes zero.</summary>
    internal double Size(Length length, string path)
    {
        if (length.Points is >= 0 and <= Limit)
        {
            return length.Points;
        }

        diagnostics.Error("SPDF-LAY-003", path, "The value cannot be used.", "Use a length from 0 to 14400 pt.");
        return 0;
    }

    private Spacing Sides(Edges? edges, string path) => edges is null
        ? default
        : new Spacing(Size(edges.Top, path), Size(edges.Right, path), Size(edges.Bottom, path), Size(edges.Left, path));

    private MeasuredText Heading(Heading heading, string path, double width)
    {
        var level = Math.Clamp(heading.Level, 1, 6);
        if (level != heading.Level)
        {
            diagnostics.Error("SPDF-LAY-002", path + "/level", $"There is no heading level {heading.Level}.", "Use a level from 1 to 6.");
        }

        var style = StyleResolver.Heading(document.Theme, heading, level, path, diagnostics);
        return Text("heading", StructureRole.H1 + level - 1, heading.Inlines, style, path, width);
    }

    private MeasuredText Text(
        string kind,
        StructureRole role,
        NodeList<InlineNode>? inlines,
        ResolvedStyle style,
        string path,
        double width)
    {
        var spans = new List<InlineSpan>();
        Flatten(inlines, path + "/inlines", style, [], spans, depth: 0);
        var overflow = false;
        var lines = spans.Count == 0 ? [] : new TextWrapper(spans, options.TextShaper).Wrap(width, style, out overflow);
        return new MeasuredText
        {
            Path = path,
            Kind = kind,
            Width = width,
            Overflow = overflow,
            Role = role,
            Style = style,
            Font = spans.Count == 0
                ? null
                : new ResolvedFont { Family = spans[0].Style.FontFamily, PostScriptName = spans[0].Font.PostScriptName },
            Lines = lines,
        };
    }

    private void Flatten(
        NodeList<InlineNode>? inlines,
        string path,
        ResolvedStyle style,
        IReadOnlyList<string> owners,
        List<InlineSpan> spans,
        int depth)
    {
        inlines ??= [];
        for (var i = 0; i < inlines.Count; i++)
        {
            var nodePath = string.Create(CultureInfo.InvariantCulture, $"{path}/{i}");
            var node = depth > MaximumDepth ? null : inlines[i];
            switch (node)
            {
                case TextRun run:
                    var runStyle = StyleResolver.Apply(style, run.Style, nodePath + "/style", diagnostics);
                    Add(run.Text, runStyle, nodePath, owners, spans, isPageNumber: false);
                    break;
                case Strong strong:
                    Flatten(
                        strong.Inlines, nodePath + "/inlines", StyleResolver.Apply(style, document.Theme?.Strong, "/theme/strong", diagnostics),
                        [.. owners, nodePath], spans, depth + 1);
                    break;
                case Emphasis emphasis:
                    Flatten(
                        emphasis.Inlines, nodePath + "/inlines", StyleResolver.Apply(style, document.Theme?.Emphasis, "/theme/emphasis", diagnostics),
                        [.. owners, nodePath], spans, depth + 1);
                    break;
                case PageNumber:
                    var page = RepeatedPage ?? BodyPageNumbers.GetValueOrDefault(nodePath, 1);
                    Add(page.ToString(CultureInfo.InvariantCulture), style, nodePath, owners, spans, isPageNumber: true);
                    break;
                case PageCount:
                    UsedPageCount = true;
                    Add(TotalPages.ToString(CultureInfo.InvariantCulture), style, nodePath, owners, spans, isPageNumber: false);
                    break;
                default:
                    diagnostics.Error("SPDF-LAY-006", nodePath, "A node is missing or nested too deeply.", "Remove the empty entry.");
                    break;
            }
        }
    }

    private void Add(string? text, ResolvedStyle style, string path, IReadOnlyList<string> owners, List<InlineSpan> spans, bool isPageNumber)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var font = options.DefaultFont;
        if (style.FontFamily is { } family)
        {
            var named = resources.Font(family, out var error);
            if (named is null)
            {
                diagnostics.Error("SPDF-FNT-004", style.FontFamilyPath!, error, "Add a TrueType font with this name to Resources.");
            }

            font = named ?? font;
        }

        if (font is null)
        {
            diagnostics.Error(
                "SPDF-FNT-003", path, "There is no font for this text, so it is left out.",
                "Set Theme.Text.FontFamily to a font in Resources, or set RenderOptions.DefaultFont.");
            return;
        }

        // There are no tab stops; a tab is a space.
        spans.Add(new InlineSpan(text.Replace('\t', ' '), font, style, path, owners, isPageNumber));
    }

    private MeasuredStack Box(Box box, string path, double width, double maxHeight, int depth)
    {
        var style = box.Style;
        var stylePath = path + "/style";
        var margin = Sides(style?.Margin, stylePath + "/margin");
        var padding = Sides(style?.Padding, stylePath + "/padding");
        var border = style?.Border is { } b ? Size(b.Width, stylePath + "/border/width") : 0;
        var inset = new Spacing(padding.Top + border, padding.Right + border, padding.Bottom + border, padding.Left + border);
        var outer = style?.Width is { } fixedWidth ? Size(fixedWidth, stylePath + "/width") + margin.Horizontal : width;
        var inner = outer - margin.Horizontal - inset.Horizontal;
        var height = style?.Height is { } fixedHeight ? Size(fixedHeight, stylePath + "/height") : (double?)null;

        return new MeasuredStack
        {
            Path = path,
            Kind = "box",
            Width = outer,
            Overflow = outer > width + MeasuredBlock.Tolerance || inner < 0,
            Margin = margin,
            Padding = inset,
            FixedHeight = height,
            Decoration = new BoxDecoration(
                style?.Background,
                style?.Border?.Color ?? default,
                border,
                style?.CornerRadius is { } radius ? Size(radius, stylePath + "/cornerRadius") : 0),
            Children = Blocks(
                box.Children, path + "/children", Math.Max(0, inner), Math.Max(0, maxHeight - margin.Vertical - inset.Vertical), depth + 1),
        };
    }

    // Boxes with a width, images with a width and spacers are fixed; everything else shares what is left.
    private MeasuredRow Row(Row row, string path, double width, double maxHeight, int depth)
    {
        var children = row.Children ?? [];
        var gap = Size(row.Gap, path + "/gap");
        var fixedWidths = new double?[children.Count];
        for (var i = 0; i < children.Count; i++)
        {
            var childPath = string.Create(CultureInfo.InvariantCulture, $"{path}/children/{i}");
            fixedWidths[i] = children[i] switch
            {
                Box { Style: { Width: { } boxWidth } style } =>
                    Size(boxWidth, childPath + "/style/width") + Sides(style.Margin, childPath + "/style/margin").Horizontal,
                Image { Width: { } imageWidth } => Math.Min(Size(imageWidth, childPath + "/width"), width),
                Spacer spacer => Size(spacer.Size, childPath + "/size"),
                _ => null,
            };
        }

        var shared = width - (gap * Math.Max(0, children.Count - 1)) - fixedWidths.Sum(static w => w ?? 0);
        var flexible = fixedWidths.Count(static w => w is null);
        var share = flexible == 0 ? 0 : Math.Max(0, shared / flexible);

        var blocks = new List<MeasuredBlock>(children.Count);
        for (var i = 0; i < children.Count; i++)
        {
            var childPath = string.Create(CultureInfo.InvariantCulture, $"{path}/children/{i}");
            var columnWidth = fixedWidths[i] ?? share;
            if (Block(children[i], childPath, columnWidth, maxHeight, depth + 1) is not { } block)
            {
                continue;
            }

            // A spacer in a row is horizontal white space.
            blocks.Add(block is MeasuredSpacer spacer ? spacer with { Width = columnWidth, Size = 0 } : block);
        }

        return new MeasuredRow
        {
            Path = path,
            Kind = "row",
            Width = width,
            Gap = gap,
            Overflow = shared < -MeasuredBlock.Tolerance || (flexible > 0 && share <= 0),
            Children = blocks,
        };
    }

    private MeasuredImage? Image(Image node, string path, double width, double maxHeight)
    {
        var image = resources.Image(node.ResourceName ?? string.Empty, out var error);
        if (image is null)
        {
            diagnostics.Error("SPDF-IMG-003", path + "/resourceName", error, "Add a JPEG or PNG with this name to Resources.");
            return null;
        }

        var requestedWidth = node.Width is { } w ? Size(w, path + "/width") : (double?)null;
        var requestedHeight = node.Height is { } h ? Size(h, path + "/height") : (double?)null;
        var (naturalWidth, naturalHeight) = (image.DisplayWidth * PointsPerPixel, image.DisplayHeight * PointsPerPixel);

        // The largest scale that honours the requested sides, then shrunk until the image fits the page.
        var scale = (requestedWidth, requestedHeight) switch
        {
            ({ } x, { } y) => Math.Min(x / naturalWidth, y / naturalHeight),
            ({ } x, null) => x / naturalWidth,
            (null, { } y) => y / naturalHeight,
            _ => 1,
        };
        scale = Math.Min(scale, Math.Min(width / naturalWidth, maxHeight > 0 ? maxHeight / naturalHeight : scale));

        return new MeasuredImage
        {
            Path = path,
            Kind = "image",
            Width = naturalWidth * scale,
            ImageHeight = naturalHeight * scale,
            Image = image,
            AlternateText = node.Alt is { IsDecorative: false } alt ? alt.Text : node.Alt is null ? string.Empty : null,
        };
    }
}
