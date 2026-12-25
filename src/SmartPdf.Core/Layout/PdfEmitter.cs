using System.Globalization;
using SmartPdf.Core.Content;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Writes the fragment tree into pages and the structure tree, and hands over the attached files.</summary>
internal sealed class PdfEmitter
{
    // Elements by the path of their node, so that a node split across pages stays one element.
    private readonly Dictionary<string, StructureElement> _elements = new(StringComparer.Ordinal);
    private readonly Dictionary<StructureElement, string> _elementPaths = [];

    // The paths preflight uses for painted content, mapped to document paths.
    private readonly Dictionary<string, string> _contentPaths = new(StringComparer.Ordinal);
    private readonly List<(DocumentPage Page, int Index, string Path)> _painted = [];
    private readonly HashSet<string> _bookmarked = new(StringComparer.Ordinal);
    private readonly DiagnosticBag _problems = new();
    private readonly Dictionary<string, LinkDestination> _destinations = new(StringComparer.Ordinal);

    // Links of content that a later page tags, added when the tags exist.
    private readonly List<(DocumentPage Page, LinkTarget Target, LayoutRect Bounds)> _laterLinks = [];

    // How the content being painted is turned; null if it is upright.
    private TransformMatrix? _turn;

    // The upright rectangle that the clipped boxes around the content leave visible, in PDF coordinates.
    private LayoutRect? _visible;

    private PdfEmitter(DocumentBuilder document) => Document = document;

    internal DocumentBuilder Document { get; }

    /// <summary>Gets what could not be written.</summary>
    internal IReadOnlyList<Diagnostic> Problems => _problems.Items;

    internal static PdfEmitter Emit(PdfDocument source, DocumentFragment layout, RenderOptions options)
    {
        var emitter = new PdfEmitter(new DocumentBuilder
        {
            CancellationToken = options.CancellationToken,
            Title = source.Title,
            Language = source.Language,
            Author = source.Author,
            FacturX = source.FacturX is { } invoice ? Identification(invoice) : null,
        });
        foreach (var (id, anchor) in layout.Anchors)
        {
            var height = layout.Pages[anchor.PageIndex].Height;
            emitter._destinations.Add(id, new LinkDestination(anchor.PageIndex, anchor.X, height - anchor.Y));
        }

        foreach (var page in layout.Pages)
        {
            options.CancellationToken.ThrowIfCancellationRequested();
            var target = emitter.Document.AddPage(page.Width, page.Height);
            foreach (var fragment in page.Background)
            {
                emitter.Paint(target, fragment, artifact: true, emitter.Document.Structure);
            }

            foreach (var fragment in page.Header)
            {
                emitter.Paint(target, fragment, artifact: true, emitter.Document.Structure);
            }

            foreach (var fragment in page.Body)
            {
                emitter.Paint(target, fragment, artifact: false, emitter.Document.Structure);
            }

            foreach (var fragment in page.Footer)
            {
                emitter.Paint(target, fragment, artifact: true, emitter.Document.Structure);
            }

            foreach (var fragment in page.Foreground)
            {
                emitter.Paint(target, fragment, artifact: true, emitter.Document.Structure);
            }
        }

        foreach (var (page, target, bounds) in emitter._laterLinks)
        {
            emitter.AddLink(page, target, bounds);
        }

        emitter.ResolveDestinations(layout);
        emitter.Attach(source, new ResourceLibrary(source, options.ResourceResolver));
        emitter.MapPaths();
        return emitter;
    }

    /// <summary>Replaces the internal path of a preflight diagnostic with the path of the node in the document.</summary>
    internal Diagnostic ToDocumentPath(Diagnostic diagnostic) => _contentPaths.TryGetValue(diagnostic.Path, out var path)
        ? diagnostic with { Path = path }
        : diagnostic;

    internal void ReportMissingGlyphs(DiagnosticBag diagnostics)
    {
        var content = _painted.Select(static p => (p.Page.Painted[p.Index], p.Path));
        var fields = Document.Pages.SelectMany(static p => p.Annotations)
            .OfType<FormWidget>()
            .SelectMany(static widget => widget.Appearance!.Normal.Painted.Select(painted => (painted, widget.Path)));
        foreach (var (painted, path) in content.Concat(fields))
        {
            if (painted.Run is { } run && run.Glyphs.Any(static g => g.GlyphId == 0))
            {
                diagnostics.Warning("SPDF-FNT-005", path, "The font has no glyph for some characters.", "Use a font that covers them.");
            }
        }
    }

    private static FacturXIdentification Identification(FacturXMetadata invoice) =>
        new(invoice.DocumentFileName, FacturXLevels.Name(invoice.ConformanceLevel), invoice.Version, invoice.DocumentType);

    // Every entry is kept, so that preflight reports the index the document has.
    private void Attach(PdfDocument source, ResourceLibrary resources)
    {
        foreach (var attachment in source.Attachments)
        {
            var error = "The attachment is missing.";
            var data = attachment is null ? null : resources.Data(attachment.ResourceName ?? string.Empty, out error);
            Document.Attachments.Add(new EmbeddedFile(
                attachment?.Name ?? string.Empty,
                attachment?.MimeType ?? string.Empty,
                attachment?.Relationship.ToString() ?? string.Empty,
                data)
            {
                Description = attachment?.Description,
                Modified = attachment?.Modified,
                DataError = data is null ? error : null,
            });
        }
    }

    private static ContentColor ToContent(Color color) => ContentColor.Rgb(color.R / 255.0, color.G / 255.0, color.B / 255.0);

    // Painted inside q/Q if the color is translucent, so that the opacity does not leak.
    private static void WithColor(DocumentPage page, Color color, bool stroke, Action paint)
    {
        if (color.A < byte.MaxValue)
        {
            page.Content.SaveState();
            page.Content.SetOpacity(color.A / 255.0, color.A / 255.0);
        }

        if (stroke)
        {
            page.Content.SetStrokeColor(ToContent(color));
        }
        else
        {
            page.Content.SetFillColor(ToContent(color));
        }

        paint();
        if (color.A < byte.MaxValue)
        {
            page.Content.RestoreState();
        }
    }

    private static void Artifact(DocumentPage page, Action paint)
    {
        page.BeginArtifact();
        paint();
        page.End();
    }

    // The element of each link destination; a block without one of its own takes that of its first content.
    private void ResolveDestinations(DocumentFragment layout)
    {
        foreach (var (id, destination) in _destinations)
        {
            var path = layout.Anchors[id].NodePath;
            destination.Element = _elements.GetValueOrDefault(path) ?? FirstElement(Document.Structure, path + "/");
        }

        StructureElement? FirstElement(StructureElement element, string prefix) =>
            _elementPaths.TryGetValue(element, out var path) && path.StartsWith(prefix, StringComparison.Ordinal)
                ? element
                : element.Kids.OfType<StructureElement>().Select(child => FirstElement(child, prefix)).FirstOrDefault(static e => e is not null);
    }

    // The bounds are in PDF coordinates, with Y at the bottom edge.
    private void AddLink(DocumentPage page, LinkTarget target, LayoutRect bounds)
    {
        LinkDestination? destination = null;
        if (target.TargetId is { } id && !_destinations.TryGetValue(id, out destination))
        {
            _problems.Error(
                "SPDF-LNK-002", target.Path + "/targetId", $"The block with the id '{id}' paints nothing, so no link leads there.",
                "Link to a block with content.", "LAY-003/R3");
            return;
        }

        page.AddLink(new LinkAnnotation(bounds.X, bounds.Y, bounds.Width, bounds.Height, target.Uri, target.Contents, LinkElement(target))
        {
            Destination = destination,
        });
    }

    private void Paint(DocumentPage page, Fragment fragment, bool artifact, StructureElement parent, bool taggedLater = false)
    {
        Document.CancellationToken.ThrowIfCancellationRequested();
        var before = page.Painted.Count;
        switch (fragment)
        {
            case BoxFragment { Rotation: not 0 } turned:
                var outer = _turn;
                var bounds = turned.Bounds;
                var matrix = TransformMatrix.Clockwise(
                    turned.Rotation, bounds.X + (bounds.Width / 2), page.Height - bounds.Y - (bounds.Height / 2));
                _turn = outer is { } around ? matrix.Then(around) : matrix;
                page.Content.SaveState();
                page.Content.Transform(matrix.A, matrix.B, matrix.C, matrix.D, matrix.E, matrix.F);
                Paint(page, turned with { Rotation = 0 }, artifact, parent, taggedLater);
                page.Content.RestoreState();
                _turn = outer;
                break;
            case BoxFragment box:
                var repeated = artifact || box.Repeated;
                var element = !repeated && box.Tag is { } tag ? Element(tag, parent) : parent;
                Decorate(page, box);
                Record(page, before, box.NodePath);
                var visibleOutside = _visible;
                if (box.Decoration.Clip)
                {
                    Clip(page, box);
                }

                foreach (var child in box.Children)
                {
                    Paint(page, child, repeated, element, taggedLater || box.TaggedLater);
                }

                if (box.Decoration.Clip)
                {
                    page.Content.RestoreState();
                    _visible = visibleOutside;
                }

                before = page.Painted.Count;
                foreach (var rule in box.Rules)
                {
                    Fill(page, rule.Bounds, rule.Color);
                }

                Record(page, before, box.NodePath);
                break;
            case TextFragment text:
                Text(page, text, artifact, parent, taggedLater);
                break;
            case ImageFragment image:
                Image(page, image, artifact, parent);
                Record(page, before, image.NodePath);
                break;
            case DividerFragment divider:
                Fill(page, divider.Bounds, divider.Color);
                Record(page, before, divider.NodePath);
                break;
            case FieldFragment field:
                Field(page, field, artifact, parent);
                break;
        }
    }

    private static void Fill(DocumentPage page, LayoutRect bounds, Color color)
    {
        if (bounds.Width > 0 && bounds.Height > 0)
        {
            Artifact(page, () => WithColor(
                page, color, stroke: false,
                () => page.FillRectangle(bounds.X, page.Height - bounds.Y - bounds.Height, bounds.Width, bounds.Height)));
        }
    }

    private static void Decorate(DocumentPage page, BoxFragment box)
    {
        var (bounds, decoration) = (box.Bounds, box.Decoration);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var y = page.Height - bounds.Y - bounds.Height;
        if (decoration.Background is { A: > 0 } background)
        {
            Artifact(page, () => WithColor(
                page, background, stroke: false,
                () => page.Content.DrawRoundedRectangle(bounds.X, y, bounds.Width, bounds.Height, decoration.CornerRadius, PathPaint.Fill)));
        }

        // A stroke is centred on its path, so the path is inset by half the width.
        var width = Math.Min(decoration.BorderWidth, Math.Min(bounds.Width, bounds.Height));
        if (width > 0 && decoration.BorderColor.A > 0)
        {
            Artifact(page, () => WithColor(page, decoration.BorderColor, stroke: true, () =>
            {
                page.Content.SetLineWidth(width);
                page.Content.DrawRoundedRectangle(
                    bounds.X + (width / 2), y + (width / 2), bounds.Width - width, bounds.Height - width,
                    Math.Max(0, decoration.CornerRadius - (width / 2)), PathPaint.Stroke);
            }));
        }
    }

    // Clips to the area inside the border, until the graphics state is restored. The state is saved outside of
    // marked content, so that the tagged content of the box can lie within it.
    private void Clip(DocumentPage page, BoxFragment box)
    {
        var (bounds, decoration) = (box.Bounds, box.Decoration);
        var shorter = Math.Max(0, Math.Min(bounds.Width, bounds.Height));
        var border = Math.Min(decoration.BorderWidth, shorter / 2);
        var radius = Math.Max(0, Math.Min(decoration.CornerRadius, shorter / 2) - border);
        var inside = new LayoutRect
        {
            X = bounds.X + border,
            Y = page.Height - bounds.Y - bounds.Height + border,
            Width = Math.Max(0, bounds.Width - (2 * border)),
            Height = Math.Max(0, bounds.Height - (2 * border)),
        };

        page.Content.SaveState();
        page.Content.ClipRoundedRectangle(inside.X, inside.Y, inside.Width, inside.Height, radius);
        var upright = _turn?.Around(inside) ?? inside;
        _visible = _visible is { } around ? Intersection(around, upright) : upright;
    }

    // Empty, with no width or height, if the rectangles do not overlap.
    private static LayoutRect Intersection(LayoutRect first, LayoutRect second)
    {
        var (left, bottom) = (Math.Max(first.X, second.X), Math.Max(first.Y, second.Y));
        var right = Math.Min(first.X + first.Width, second.X + second.Width);
        var top = Math.Min(first.Y + first.Height, second.Y + second.Height);
        return new LayoutRect { X = left, Y = bottom, Width = Math.Max(0, right - left), Height = Math.Max(0, top - bottom) };
    }

    private void Image(DocumentPage page, ImageFragment image, bool artifact, StructureElement parent)
    {
        var bounds = image.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        if (artifact || image.AlternateText is null)
        {
            page.BeginArtifact();
        }
        else
        {
            page.BeginElement(Element(new StructureTag(image.NodePath, image.NodePath, StructureRole.Figure), parent, image.AlternateText));
        }

        image.Image.Draw(Document, page, bounds.X, page.Height - bounds.Y - bounds.Height, bounds.Width, bounds.Height);
        page.End();
    }

    // The label is content of the page. The field is an annotation with a Form element that only refers to it.
    private void Field(DocumentPage page, FieldFragment field, bool artifact, StructureElement parent)
    {
        if (field.Label is { } label)
        {
            Text(page, label, artifact, parent, taggedLater: false);
        }

        if (artifact)
        {
            _problems.Error(
                "SPDF-FRM-005", field.NodePath, "A form field cannot be in content that repeats on pages, so it is left out.",
                "Move the field into the content of a section.", "DOC-003/R1");
            return;
        }

        // The rectangle of a form field is always upright.
        if (_turn is not null)
        {
            _problems.Error(
                "SPDF-LAY-009", field.NodePath, "A form field cannot be turned, so it is left out.",
                "Remove the rotation around the field.", "LAY-004/R2");
            return;
        }

        var bounds = field.Field;
        if (bounds.Width < 1 || bounds.Height < 1)
        {
            _problems.Error(
                "SPDF-LAY-003", field.NodePath, "The field has no size, so it is left out.",
                "Make it at least 1 pt wide and high.", "DOC-003/R1");
            return;
        }

        var element = Element(new StructureTag(field.NodePath, field.NodePath, StructureRole.Form), parent);
        page.AddWidget(Widget(field, element, page.Height - bounds.Y - bounds.Height));
    }

    private static FormWidget Widget(FieldFragment field, StructureElement element, double y)
    {
        var bounds = field.Field;
        var color = ToContent(field.Style.Color);
        var quadding = field.Style.Align switch { TextAlign.Center => 1, TextAlign.End => 2, _ => 0 };
        AppearanceText[] text =
        [
            .. field.Text.Select(s => new AppearanceText(s.Run, s.FontSize, s.X, bounds.Height - s.Baseline, ToContent(s.Color))),
        ];

        return field.Node switch
        {
            TextField node => new TextWidget(element)
            {
                Name = node.Name ?? string.Empty,
                Path = field.NodePath,
                Tooltip = node.Label,
                X = bounds.X,
                Y = y,
                Width = bounds.Width,
                Height = bounds.Height,
                ReadOnly = node.ReadOnly,
                Required = node.Required,
                Font = field.Font!,
                FontSize = field.Style.FontSize.Points,
                Color = color,
                Quadding = quadding,
                Text = text,
                Value = node.Value?.ReplaceLineEndings("\r"),
                Multiline = node.Multiline,
                MaxLength = node.MaxLength,
            },
            Dropdown node => new ChoiceWidget(element)
            {
                Name = node.Name ?? string.Empty,
                Path = field.NodePath,
                Tooltip = node.Label,
                X = bounds.X,
                Y = y,
                Width = bounds.Width,
                Height = bounds.Height,
                ReadOnly = node.ReadOnly,
                Font = field.Font!,
                FontSize = field.Style.FontSize.Points,
                Color = color,
                Quadding = quadding,
                Text = text,
                Options = [.. node.Options.Select(static option => option ?? string.Empty)],
                Selected = node.Selected,
            },
            _ => new CheckBoxWidget(element)
            {
                Name = ((CheckBox)field.Node).Name ?? string.Empty,
                Path = field.NodePath,
                Tooltip = ((CheckBox)field.Node).Label,
                X = bounds.X,
                Y = y,
                Width = bounds.Width,
                Height = bounds.Height,
                ReadOnly = ((CheckBox)field.Node).ReadOnly,
                Checked = ((CheckBox)field.Node).Checked,
            },
        };
    }

    private void Text(DocumentPage page, TextFragment text, bool artifact, StructureElement parent, bool taggedLater)
    {
        var underlines = new Underlines();
        StructureElement? open = null;
        var inArtifact = false;
        var links = new List<(LinkTarget Target, double Left, double Right, double Bottom, double Height)>();
        var top = text.Bounds.Y;
        foreach (var line in text.Lines)
        {
            var firstOfLine = links.Count;
            foreach (var span in line.Spans)
            {
                if (artifact)
                {
                    if (!inArtifact)
                    {
                        page.BeginArtifact();
                        inArtifact = true;
                    }
                }
                else
                {
                    var element = Element(text.Tag ?? new StructureTag(text.NodePath, text.NodePath, text.Role), parent);
                    foreach (var owner in span.Source.Owners)
                    {
                        element = Element(new StructureTag(owner.Path, owner.Path, owner.Role), element);
                    }

                    // Consecutive text of one element shares one marked content sequence.
                    if (element != open)
                    {
                        if (open is not null)
                        {
                            page.End();
                        }

                        page.BeginElement(element);
                        open = element;
                    }
                }

                var before = page.Painted.Count;
                WithColor(page, span.Color, stroke: false, () => page.ShowText(span.Run, span.FontSize, span.X, page.Height - span.Baseline));
                Record(page, before, span.Source.Path);
                if (span.Source.Style.Underline)
                {
                    underlines.Add(span, VisibleWidth(span));
                }

                if (span.Source.Link is { } target)
                {
                    var right = span.X + VisibleWidth(span);
                    if (links.Count > firstOfLine && links[^1].Target == target)
                    {
                        links[^1] = links[^1] with { Right = right };
                    }
                    else
                    {
                        links.Add((target, span.X, right, page.Height - top - line.Height, line.Height));
                    }
                }
            }

            top += line.Height;
        }

        if (open is not null || inArtifact)
        {
            page.End();
        }

        // Outside the tagged content, where artifacts belong.
        foreach (var line in underlines.Lines)
        {
            Fill(page, line.Bounds, line.Color);
        }

        // A line that only holds the space before a wrap has nothing to click.
        foreach (var (target, left, right, bottom, height) in links.Where(static l => l.Right > l.Left))
        {
            var bounds = new LayoutRect { X = left, Y = bottom, Width = right - left, Height = height };
            bounds = _turn?.Around(bounds) ?? bounds;
            if (_visible is { } visible)
            {
                // What a clip hides cannot be clicked.
                bounds = Intersection(bounds, visible);
                if (bounds.Width <= 0 || bounds.Height <= 0)
                {
                    continue;
                }
            }

            if (taggedLater)
            {
                _laterLinks.Add((page, target, bounds));
            }
            else
            {
                AddLink(page, target, bounds);
            }
        }

        if (!artifact && !string.IsNullOrEmpty(text.OutlineTitle) && open is not null && _bookmarked.Add(text.NodePath))
        {
            // The heading itself, not a link or span inside it that was painted last.
            Document.Outlines.Add(new OutlineEntry(
                text.Role - StructureRole.H1 + 1, text.OutlineTitle, page.Index, text.Bounds.X, page.Height - text.Bounds.Y)
            {
                Element = Element(text.Tag ?? new StructureTag(text.NodePath, text.NodePath, text.Role), parent),
            });
        }
    }

    // Without spaces at the end, which are not visible.
    private static double VisibleWidth(SpanFragment span)
    {
        var glyphs = span.Run.Glyphs;
        var count = glyphs.Count;
        while (count > 0 && span.Run.Text[glyphs[count - 1].ClusterIndex] == ' ')
        {
            count--;
        }

        return glyphs.Take(count).Sum(static g => (long)g.AdvanceX) * span.FontSize / span.Run.Font.UnitsPerEm;
    }

    // Text of the body has made the element. A link that only appears in repeated content gets one of its own, once.
    private StructureElement LinkElement(LinkTarget target) => _elements.TryGetValue(target.Path, out var element)
        ? element
        : Element(
            new StructureTag(target.Path, target.Path, StructureRole.Link)
            {
                Parent = new StructureTag(target.Path + "#block", target.Path, StructureRole.P),
            },
            Document.Structure);

    private StructureElement Element(StructureTag tag, StructureElement parent, string? alternateText = null)
    {
        if (!_elements.TryGetValue(tag.Key, out var element))
        {
            var owner = tag.Parent is null ? parent : Element(tag.Parent, parent);
            element = owner.Add(tag.Role, alternateText);
            element.Attributes = tag.Attributes;
            element.Id = tag.Id;
            _elements.Add(tag.Key, element);
            _elementPaths.Add(element, tag.NodePath);
        }

        return element;
    }

    private void Record(DocumentPage page, int before, string path)
    {
        for (var i = before; i < page.Painted.Count; i++)
        {
            _painted.Add((page, i, path));
        }
    }

    private void MapPaths()
    {
        foreach (var (page, index, path) in _painted)
        {
            _contentPaths[string.Create(CultureInfo.InvariantCulture, $"/pages/{page.Index}/content/{index}")] = path;
        }

        Map(Document.Structure, "/structure");

        // Follows the numbering of preflight: child elements only, in order.
        void Map(StructureElement element, string structurePath)
        {
            if (_elementPaths.TryGetValue(element, out var path))
            {
                _contentPaths[structurePath] = path;
            }

            var index = 0;
            foreach (var child in element.Kids.OfType<StructureElement>())
            {
                Map(child, string.Create(CultureInfo.InvariantCulture, $"{structurePath}/{index++}"));
            }
        }
    }
}
