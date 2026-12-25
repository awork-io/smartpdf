using System.Globalization;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Model;
using Anchor = SmartPdf.Core.Model.Anchor;

namespace SmartPdf.Core.Layout;

/// <summary>Gives every block its size for a given width.</summary>
internal sealed class BlockMeasurer(PdfDocument document, RenderOptions options, ResourceLibrary resources, DiagnosticBag diagnostics)
{
    // PDF allows nothing larger than a page of this size.
    internal const double Limit = 14_400;

    internal const int MaximumDepth = 64;

    private static readonly Color DividerColor = Color.Rgb(191, 191, 191);

    /// <summary>The value of <see cref="PageCount"/> nodes.</summary>
    internal int TotalPages { get; set; } = 1;

    /// <summary>The page of header and footer fields; <see langword="null"/> while measuring the body.</summary>
    internal int? RepeatedPage { get; set; }

    /// <summary>The page each page number in the body was on in the previous pass.</summary>
    internal IReadOnlyDictionary<string, int> BodyPageNumbers { get; set; } = new Dictionary<string, int>();

    internal bool UsedPageCount { get; private set; }

    /// <summary>The blocks that links can lead to.</summary>
    internal required DocumentIds Ids { get; init; }

    /// <summary>The text styles of the enclosing tables and lists.</summary>
    internal IReadOnlyList<TextLayer> Layers { get; set; } = [];

    /// <summary>How many lists enclose the block being measured.</summary>
    internal int ListDepth { get; set; }

    internal DiagnosticBag Diagnostics => diagnostics;

    /// <summary>The frame of the layer being measured; <see langword="null"/> in the flow of a section.</summary>
    internal LayerFrame? Frame { get; private set; }

    /// <summary>Measures sibling blocks; missing and unusable ones are left out.</summary>
    internal List<MeasuredBlock> Blocks(NodeList<BlockNode>? nodes, string path, double width, double maxHeight, int depth) =>
        Blocks(nodes, path, width, maxHeight, depth, out _);

    /// <summary>
    /// Measures sibling blocks. A page break becomes a break before the next block; <paramref name="breakAfter"/>
    /// is set if there is none, so that the break applies to what follows the enclosing block.
    /// </summary>
    internal List<MeasuredBlock> Blocks(
        NodeList<BlockNode>? nodes,
        string path,
        double width,
        double maxHeight,
        int depth,
        out bool breakAfter)
    {
        breakAfter = false;

        // C# callers can pass null where the types forbid it.
        nodes ??= [];
        var blocks = new List<MeasuredBlock>(nodes.Count);
        for (var i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] is PageBreak)
            {
                breakAfter = true;
            }
            else if (Block(nodes[i], string.Create(CultureInfo.InvariantCulture, $"{path}/{i}"), width, maxHeight, depth) is { } block)
            {
                blocks.Add(breakAfter ? block with { BreakBefore = true } : block);
                breakAfter = false;
            }
        }

        return blocks;
    }

    internal MeasuredBlock? Block(BlockNode? node, string path, double width, double maxHeight, int depth)
    {
        options.CancellationToken.ThrowIfCancellationRequested();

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
            Paragraph paragraph => Paragraph(paragraph, path, width),
            Row row => Row(row, path, width, maxHeight, depth),
            Column column => Column(column, path, width, maxHeight, depth),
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
            Table table => new TableMeasurer(this, diagnostics).Table(table, path, width, maxHeight, depth),
            List list => new ListMeasurer(this, diagnostics).List(list, path, width, maxHeight, depth),
            LayerStack stack => LayerStack(stack, path, width, maxHeight, depth),
            Positioned positioned => Positioned(positioned, path, width, maxHeight, depth),
            TextField or CheckBox or Dropdown => new FieldMeasurer(this, diagnostics).Field(node, path, width),

            // Blocks() handles page breaks. As a header, a footer or a row column there is nothing to break, so
            // one falls through to nothing here.
            _ => null,
        };

        // A block may already have these from a node inside it.
        return block is null
            ? null
            : block with
            {
                KeepTogether = node.KeepTogether || block.KeepTogether,
                KeepWithNext = node.KeepWithNext || block.KeepWithNext,
                BreakBefore = node.BreakBefore || block.BreakBefore,
            };
    }

    /// <summary>
    /// The blocks of one layer, in paint order, all to be placed at the top left corner of the frame: the layer
    /// itself, which fills the frame, and then what it positions.
    /// </summary>
    internal List<MeasuredBlock> Layer(BlockNode? node, string path, double width, double height, int depth)
    {
        var (outer, frame) = (Frame, new LayerFrame(width, height));
        Frame = frame;
        var block = Block(node, path, width, height, depth);
        Frame = outer;

        if (block is null)
        {
            return [.. frame.Positioned];
        }

        block = Stretch(block, height);
        if (block.Height > height + MeasuredBlock.Tolerance)
        {
            block = block with { Overflow = true };
        }

        return [block, .. frame.Positioned];
    }

    /// <summary>Whether a node is left out of the flow, so that it is not a column of a row.</summary>
    internal bool TakesNoSpace(BlockNode? node) => node is PageBreak || (node is Positioned && Frame is not null);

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

    internal Spacing Sides(Edges? edges, string path) => edges is null
        ? default
        : new Spacing(Size(edges.Top, path), Size(edges.Right, path), Size(edges.Bottom, path), Size(edges.Left, path));

    private MeasuredText Paragraph(Paragraph paragraph, string path, double width)
    {
        var text = Text(
            "paragraph", StructureRole.P, paragraph.Inlines, ParagraphStyle(paragraph, path), path, width, LineLimit(paragraph, path));
        return text with
        {
            Orphans = LineCount(paragraph.Orphans, path + "/orphans"),
            Widows = LineCount(paragraph.Widows, path + "/widows"),
        };
    }

    private int LineCount(int? value, string path)
    {
        if (value is null or >= 1)
        {
            return value ?? 2;
        }

        diagnostics.Error("SPDF-LAY-003", path, "The value cannot be used.", "Use a number of lines from 1.", "LAY-003/R4");
        return 1;
    }

    private MeasuredText Heading(Heading heading, string path, double width)
    {
        var level = Math.Clamp(heading.Level, 1, 6);
        if (level != heading.Level)
        {
            diagnostics.Error("SPDF-LAY-002", path + "/level", $"There is no heading level {heading.Level}.", "Use a level from 1 to 6.");
        }

        var text = Text("heading", StructureRole.H1 + level - 1, heading.Inlines, HeadingStyle(heading, level, path), path, width);
        return text with { OutlineTitle = Title(heading.Inlines) };
    }

    internal ResolvedStyle HeadingStyle(Heading heading, int level, string path) =>
        StyleResolver.Heading(document.Theme, heading, level, path, Layers, diagnostics);

    internal ResolvedStyle ParagraphStyle(Paragraph paragraph, string path) =>
        StyleResolver.Paragraph(document.Theme, paragraph, path, Layers, diagnostics);

    internal TextWrapper Wrapper(IReadOnlyList<InlineSpan> spans) => new(spans, options.TextShaper, options.CancellationToken);

    /// <summary>The line limit of a paragraph; an unusable one is reported and ignored.</summary>
    internal int? LineLimit(Paragraph paragraph, string path)
    {
        if (paragraph.MaxLines is null or >= 1)
        {
            return paragraph.MaxLines;
        }

        diagnostics.Error("SPDF-LAY-011", path + "/maxLines", "The value cannot be used.", "Use a number of lines from 1.", "LAY-005/R1");
        return null;
    }

    internal List<InlineSpan> Spans(NodeList<InlineNode>? inlines, string path, ResolvedStyle style)
    {
        var spans = new List<InlineSpan>();
        Flatten(inlines, path, style, [], spans, depth: 0, inLink: false);
        return spans;
    }

    /// <summary>One text in one style as a span; empty if there is no font for it.</summary>
    internal List<InlineSpan> Span(string text, ResolvedStyle style, string path)
    {
        var spans = new List<InlineSpan>();
        Add(text, style, path, [], spans, isPageNumber: false);
        return spans;
    }

    /// <summary>The font of a style; <see langword="null"/>, and reported, if there is none.</summary>
    internal TrueTypeFont? Font(ResolvedStyle style, string path)
    {
        // There is no bold italic default font, so bold wins.
        var font = style switch
        {
            { Weight: FontWeight.Bold } => options.DefaultBoldFont,
            { FontStyle: FontStyle.Italic } => options.DefaultItalicFont,
            _ => null,
        } ?? options.DefaultFont;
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
        }

        return font;
    }

    /// <summary>A list marker: one short text in a column of its own.</summary>
    internal MeasuredText Label(string text, ResolvedStyle style, string path, double width)
    {
        var spans = new List<InlineSpan>();
        Add(text, style, path, [], spans, isPageNumber: false);
        var label = Wrapped("listLabel", StructureRole.Lbl, spans, style, path, width);
        return label with { KeepTogether = true };
    }

    internal double LabelWidth(string text, ResolvedStyle style, string path)
    {
        var spans = new List<InlineSpan>();
        Add(text, style, path, [], spans, isPageNumber: false);
        return spans.Count == 0 ? 0 : Wrapper(spans).Widths().Maximum;
    }

    /// <summary>The width an image asks for; zero if it cannot be used.</summary>
    internal double ImageWidth(Image node)
    {
        if (node.Width is { Points: >= 0 and <= Limit } width)
        {
            return width.Points;
        }

        return resources.Image(node.ResourceName ?? string.Empty, out _, out _)?.Width ?? 0;
    }

    // The text of a heading for its bookmark, on one line.
    private static string Title(NodeList<InlineNode>? inlines)
    {
        var title = new System.Text.StringBuilder();
        Append(inlines, depth: 0);
        return title.ToString().Trim();

        void Append(NodeList<InlineNode>? nodes, int depth)
        {
            foreach (var node in depth > MaximumDepth ? [] : nodes ?? [])
            {
                switch (node)
                {
                    case TextRun run:
                        foreach (var c in run.Text ?? string.Empty)
                        {
                            if (c is not ('\u00AD' or '\u200B'))
                            {
                                title.Append(char.IsControl(c) || c is '\u2028' or '\u2029' ? ' ' : c);
                            }
                        }

                        break;
                    case Strong strong:
                        Append(strong.Inlines, depth + 1);
                        break;
                    case Emphasis emphasis:
                        Append(emphasis.Inlines, depth + 1);
                        break;
                    case Link link when link.Inlines is { Count: > 0 }:
                        Append(link.Inlines, depth + 1);
                        break;
                    case Link link:
                        title.Append(link.Uri ?? link.TargetId);
                        break;
                }
            }
        }
    }

    private MeasuredText Text(
        string kind,
        StructureRole role,
        NodeList<InlineNode>? inlines,
        ResolvedStyle style,
        string path,
        double width,
        int? maxLines = null)
    {
        return Wrapped(kind, role, Spans(inlines, path + "/inlines", style), style, path, width, maxLines);
    }

    internal MeasuredText Wrapped(
        string kind,
        StructureRole role,
        List<InlineSpan> spans,
        ResolvedStyle style,
        string path,
        double width,
        int? maxLines = null)
    {
        var overflow = false;
        var lines = spans.Count == 0 ? [] : Wrapper(spans).Wrap(width, style, out overflow, maxLines);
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
        IReadOnlyList<InlineOwner> owners,
        List<InlineSpan> spans,
        int depth,
        bool inLink)
    {
        inlines ??= [];
        for (var i = 0; i < inlines.Count; i++)
        {
            var nodePath = string.Create(CultureInfo.InvariantCulture, $"{path}/{i}");
            var node = depth > MaximumDepth ? null : inlines[i];
            switch (node)
            {
                case TextRun run:
                    var named = StyleResolver.Named(style, document.Theme, run.StyleName, nodePath, diagnostics);
                    var runStyle = StyleResolver.Apply(named, run.Style, nodePath + "/style", diagnostics);
                    Add(run.Text, runStyle, nodePath, owners, spans, isPageNumber: false);
                    break;
                case Strong strong:
                    var strongStyle = StyleResolver.Strong(style, document.Theme, diagnostics);
                    Flatten(
                        strong.Inlines, nodePath + "/inlines",
                        StyleResolver.Named(strongStyle, document.Theme, strong.StyleName, nodePath, diagnostics),
                        [.. owners, new InlineOwner(nodePath, StructureRole.Span)], spans, depth + 1, inLink);
                    break;
                case Emphasis emphasis:
                    var emphasisStyle = StyleResolver.Emphasis(style, document.Theme, diagnostics);
                    Flatten(
                        emphasis.Inlines, nodePath + "/inlines",
                        StyleResolver.Named(emphasisStyle, document.Theme, emphasis.StyleName, nodePath, diagnostics),
                        [.. owners, new InlineOwner(nodePath, StructureRole.Span)], spans, depth + 1, inLink);
                    break;
                case Link link:
                    Link(link, nodePath, style, owners, spans, depth, inLink);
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

    private void Link(
        Link link,
        string path,
        ResolvedStyle style,
        IReadOnlyList<InlineOwner> owners,
        List<InlineSpan> spans,
        int depth,
        bool inLink)
    {
        if (LinkProblem(link, path, inLink, out var uri) is { } problem)
        {
            diagnostics.Error(problem.Code, problem.Path, problem.Message, problem.Fix, problem.Requirement);
            var plainStyle = StyleResolver.Named(style, document.Theme, link.StyleName, path, diagnostics);
            Flatten(link.Inlines, path + "/inlines", plainStyle, owners, spans, depth + 1, inLink);
            return;
        }

        var linkStyle = StyleResolver.Named(
            StyleResolver.Link(style, document.Theme, diagnostics), document.Theme, link.StyleName, path, diagnostics);
        IReadOnlyList<InlineOwner> inner = [.. owners, new InlineOwner(path, StructureRole.Link)];
        var first = spans.Count;
        var shown = link.Uri ?? link.TargetId!;
        if (link.Inlines is { Count: > 0 })
        {
            Flatten(link.Inlines, path + "/inlines", linkStyle, inner, spans, depth + 1, inLink: true);
        }
        else
        {
            Add(shown, linkStyle, path, inner, spans, isPageNumber: false);
        }

        var contents = string.IsNullOrWhiteSpace(link.Alt)
            ? string.Concat(spans.Skip(first).Select(static s => s.Text)).Trim()
            : link.Alt;
        var target = new LinkTarget(path, link.Uri is null ? null : uri, contents.Length > 0 ? contents : shown) { TargetId = link.TargetId };
        for (var i = first; i < spans.Count; i++)
        {
            spans[i] = spans[i] with { Link = target };
        }
    }

    // Why the text cannot be a link; null if it can. "uri" is the encoded target outside the document.
    private (string Code, string Path, string Message, string Fix, string Requirement)? LinkProblem(
        Link link,
        string path,
        bool inLink,
        out string uri)
    {
        uri = string.Empty;
        if (inLink)
        {
            return ("SPDF-LNK-001", path, "A link cannot contain a link.", "Put the links next to each other.", "LAY-002/R3");
        }

        if ((link.Uri is null) == (link.TargetId is null))
        {
            return (
                "SPDF-LNK-001", path, "A link has either a URI or a target in the document.",
                "Set exactly one of uri and targetId.", "LAY-003/R3");
        }

        if (link.TargetId is { } id)
        {
            return Ids.Blocks.ContainsKey(id)
                ? null
                : ("SPDF-LNK-002", path + "/targetId", $"There is no block with the id '{id}'.", "Set this id on a block.", "LAY-003/R3");
        }

        return LinkUri.TryEncode(link.Uri, out uri)
            ? null
            : (
                "SPDF-LNK-001", path + "/uri", $"'{link.Uri}' is not a supported link target.",
                "Use an http, https, mailto or tel URI.", "LAY-002/R3");
    }

    private void Add(string? text, ResolvedStyle style, string path, IReadOnlyList<InlineOwner> owners, List<InlineSpan> spans, bool isPageNumber)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (Font(style, path) is not { } font)
        {
            return;
        }

        // There are no tab stops; a tab is a space.
        spans.Add(new InlineSpan(text.Replace('\t', ' '), font, style, path, owners, isPageNumber));
    }

    private MeasuredStack Column(Column column, string path, double width, double maxHeight, int depth)
    {
        var gap = Size(column.Gap, path + "/gap");
        var children = Blocks(column.Children, path + "/children", width, maxHeight, depth + 1, out var breakAfter);
        return new MeasuredStack
        {
            Path = path,
            Kind = "column",
            Width = width,
            Gap = gap,
            Children = children,
            BreakAfter = breakAfter,
        };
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

        var children = Blocks(
            box.Children, path + "/children", Math.Max(0, inner), Math.Max(0, maxHeight - margin.Vertical - inset.Vertical), depth + 1,
            out var breakAfter);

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
                style?.CornerRadius is { } radius ? Size(radius, stylePath + "/cornerRadius") : 0)
            {
                Clip = style?.Clip ?? false,
            },
            Children = children,
            BreakAfter = breakAfter,
        };
    }

    // Boxes, images and fields with a width and spacers are fixed; everything else shares what is left.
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
                TextField { Width: { } fieldWidth } => Math.Min(Size(fieldWidth, childPath + "/width"), width),
                Dropdown { Width: { } fieldWidth } => Math.Min(Size(fieldWidth, childPath + "/width"), width),
                Spacer spacer => Size(spacer.Size, childPath + "/size"),
                _ when TakesNoSpace(children[i]) => 0,
                _ => null,
            };
        }

        // A page break is not a column, and neither is a block that is placed in the frame.
        var columns = children.Count(c => !TakesNoSpace(c));
        var shared = width - (gap * Math.Max(0, columns - 1)) - fixedWidths.Sum(static w => w ?? 0);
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

    // A box without a height of its own takes the given one.
    private static MeasuredBlock Stretch(MeasuredBlock block, double height) =>
        block is MeasuredStack { Kind: "box", FixedHeight: null } box
            ? box with { FixedHeight = Math.Max(0, height - box.Margin.Vertical) }
            : block;

    private MeasuredLayers LayerStack(LayerStack stack, string path, double width, double maxHeight, int depth)
    {
        var primary = Block(stack.Primary, path + "/primary", width, maxHeight, depth + 1);
        var margin = primary switch
        {
            MeasuredStack box => box.Margin,
            MeasuredLayers layers => layers.Margin,
            _ => default,
        };
        var (outerWidth, outerHeight) = (primary?.Width ?? width, primary?.Height ?? 0);
        var (frameWidth, frameHeight) = (Math.Max(0, outerWidth - margin.Horizontal), Math.Max(0, outerHeight - margin.Vertical));

        return new MeasuredLayers
        {
            Path = path,
            Kind = "stack",
            Width = outerWidth,
            Margin = margin,
            Primary = primary,
            Background = StackLayers(stack.Background, path + "/background"),
            Foreground = StackLayers(stack.Foreground, path + "/foreground"),

            // A heading stays with what follows it, also with layers around it.
            KeepWithNext = primary is { KeepWithNext: true } or { Kind: "heading" },
        };

        List<MeasuredBlock> StackLayers(NodeList<BlockNode> nodes, string layersPath) =>
        [
            .. nodes.SelectMany((node, i) => Layer(
                node, string.Create(CultureInfo.InvariantCulture, $"{layersPath}/{i}"), frameWidth, frameHeight, depth + 1)),
        ];
    }

    // Takes the block out of the flow and adds it to the frame. Without a frame it stays in the flow.
    private MeasuredBlock? Positioned(Positioned node, string path, double width, double maxHeight, int depth)
    {
        var childPath = path + "/child";
        if (Frame is not { } frame)
        {
            diagnostics.Error(
                "SPDF-LAY-009", path, "There is no page or stack to place this block in, so it is placed in the flow.",
                "Move it into the background or foreground of a section or of a stack.", "LAY-004/R2");
            return Block(node.Child, childPath, width, maxHeight, depth + 1);
        }

        var x = Coordinate(node.X, path + "/x");
        var y = Coordinate(node.Y, path + "/y");
        var requestedWidth = node.Width is { } w ? Size(w, path + "/width") : (double?)null;
        var requestedHeight = node.Height is { } h ? Size(h, path + "/height") : (double?)null;
        var rotation = node.Rotation;
        if (!double.IsFinite(rotation))
        {
            diagnostics.Error("SPDF-LAY-003", path + "/rotation", "The value cannot be used.", "Use a number of degrees.", "LAY-004/R2");
            rotation = 0;
        }

        // Positioned blocks inside this one are painted after it.
        var index = frame.Positioned.Count;
        var available = requestedWidth ?? NaturalWidth(node.Child, childPath, frame.Width, depth + 1);
        var child = Block(node.Child, childPath, available, requestedHeight ?? frame.Height, depth + 1);
        if (child is null)
        {
            return null;
        }

        if (requestedHeight is { } fill)
        {
            child = Stretch(child, fill);
        }

        var (boxWidth, boxHeight) = (requestedWidth ?? child.Width, requestedHeight ?? child.Height);
        var left = node.Anchor switch
        {
            Anchor.TopRight or Anchor.BottomRight => frame.Width - boxWidth - x,
            Anchor.Center => ((frame.Width - boxWidth) / 2) + x,
            _ => x,
        };
        var top = node.Anchor switch
        {
            Anchor.BottomLeft or Anchor.BottomRight => frame.Height - boxHeight - y,
            Anchor.Center => ((frame.Height - boxHeight) / 2) + y,
            _ => y,
        };

        frame.Positioned.Insert(index, new MeasuredPositioned
        {
            Path = path,
            Kind = "positioned",
            Width = boxWidth,
            BoxHeight = boxHeight,
            Left = left,
            Top = top,
            Rotation = rotation % 360,
            Child = child,
            Overflow = child.Width > boxWidth + MeasuredBlock.Tolerance || child.Height > boxHeight + MeasuredBlock.Tolerance,
        });
        return null;
    }

    // As wide as the content needs without wrapping. Content without a width of its own takes that of the frame.
    private double NaturalWidth(BlockNode? node, string path, double frameWidth, int depth)
    {
        var natural = new ContentWidths(this).Of(node, path, depth).Maximum;
        return natural > 0 ? Math.Min(natural + MeasuredBlock.Tolerance, frameWidth) : frameWidth;
    }

    // An offset, which may be negative; an unusable one is reported and becomes zero.
    private double Coordinate(Length length, string path)
    {
        if (length.Points is >= -Limit and <= Limit)
        {
            return length.Points;
        }

        diagnostics.Error("SPDF-LAY-003", path, "The value cannot be used.", "Use a length from -14400 to 14400 pt.", "LAY-004/R2");
        return 0;
    }

    private MeasuredImage? Image(Image node, string path, double width, double maxHeight)
    {
        var name = node.ResourceName ?? string.Empty;
        var image = resources.Image(name, out var error, out var problems);

        // The decoder names places inside the graphic; the document path is that of the image.
        foreach (var problem in problems)
        {
            var place = problem.Path.Length == 0 ? string.Empty : $" at {problem.Path}";
            diagnostics.Add(problem with { Path = path + "/resourceName", Message = $"Image '{name}'{place}: {problem.Message}" });
        }

        if (image is null)
        {
            if (!problems.Any(static p => p.Severity == DiagnosticSeverity.Error))
            {
                diagnostics.Error(
                    "SPDF-IMG-003", path + "/resourceName", error,
                    options.VectorDecoder is null
                        ? "Add a JPEG or PNG with this name to Resources. SVG needs RenderOptions.VectorDecoder."
                        : "Add a JPEG, PNG or SVG with this name to Resources.");
            }

            return null;
        }

        var requestedWidth = node.Width is { } w ? Size(w, path + "/width") : (double?)null;
        var requestedHeight = node.Height is { } h ? Size(h, path + "/height") : (double?)null;
        var (naturalWidth, naturalHeight) = (image.Width, image.Height);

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
