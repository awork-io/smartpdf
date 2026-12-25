using System.Globalization;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Fills pages, repeating the layout until page numbers and the page count are stable.</summary>
internal static class Paginator
{
    private const int MaximumPasses = 6;

    /// <summary>The pages of a document; none, and reported, if the page limit does not allow them.</summary>
    internal static DocumentFragment Layout(PdfDocument document, RenderOptions options, DiagnosticBag diagnostics)
    {
        if (options.MaxPages < 1)
        {
            diagnostics.Error(
                "SPDF-LAY-010", "/sections", "The page limit allows no page.",
                "Set RenderOptions.MaxPages to 1 or more, or leave it unset.", "LAY-005/R3");
            return new DocumentFragment([]);
        }

        var resources = new ResourceLibrary(document, options.ResourceResolver, options.VectorDecoder);
        var ids = DocumentIds.Collect(document, diagnostics);
        var pageCount = 1;
        IReadOnlyDictionary<string, int> pageNumbers = new Dictionary<string, int>();
        for (var pass = 1; ; pass++)
        {
            options.CancellationToken.ThrowIfCancellationRequested();

            // Only the problems of the last pass count.
            var found = new DiagnosticBag();
            var measurer = new BlockMeasurer(document, options, resources, found)
            {
                Ids = ids,
                TotalPages = pageCount,
                BodyPageNumbers = pageNumbers,
            };
            if (Pages(document, options, measurer, found) is not { } pages)
            {
                diagnostics.AddRange(found.Items);
                return new DocumentFragment([]);
            }

            var actual = PageNumbers(pages);
            var stable = (!measurer.UsedPageCount || pages.Count == pageCount)
                && actual.All(field => pageNumbers.GetValueOrDefault(field.Key, 1) == field.Value);

            if (stable || pass == MaximumPasses)
            {
                if (!stable)
                {
                    found.Warning(
                        "SPDF-LAY-004", "/sections", "Page numbers kept changing the layout; some may be wrong.",
                        "Give the text with page fields a line of its own.");
                }

                ReportOverflows(pages, found);
                diagnostics.AddRange(found.Items);
                return new DocumentFragment(pages) { Anchors = Anchors(pages, ids) };
            }

            pageCount = pages.Count;
            pageNumbers = actual;
        }
    }

    private static List<PageFragment>? Pages(
        PdfDocument document,
        RenderOptions options,
        BlockMeasurer measurer,
        DiagnosticBag diagnostics)
    {
        var pages = new List<PageFragment>();
        for (var s = 0; s < document.Sections.Count; s++)
        {
            var path = string.Create(CultureInfo.InvariantCulture, $"/sections/{s}");
            if (document.Sections[s] is { } section)
            {
                if (!Section(section, s, path, options, measurer, pages, diagnostics))
                {
                    return null;
                }
            }
            else
            {
                diagnostics.Error("SPDF-LAY-006", path, "A section is missing.", "Remove the empty entry.");
            }
        }

        if (pages.Count == 0)
        {
            diagnostics.Warning("SPDF-LAY-005", "/sections", "The document has no sections; a blank page is written.", "Add a section.");
            pages.Add(new PageFragment { SectionIndex = 0, Width = PageSize.A4.Width.Points, Height = PageSize.A4.Height.Points, Header = [], Body = [], Footer = [] });
        }

        return pages;
    }

    // False if the pages of the section do not fit under the page limit.
    private static bool Section(
        Section section,
        int index,
        string path,
        RenderOptions options,
        BlockMeasurer measurer,
        List<PageFragment> pages,
        DiagnosticBag diagnostics)
    {
        var (width, height, margin) = Geometry(section.Page, path + "/page", measurer, diagnostics);
        var (areaWidth, areaHeight) = (width - margin.Horizontal, height - margin.Vertical);

        measurer.RepeatedPage = pages.Count + 1;
        var header = section.Header is null ? null : measurer.Block(section.Header, path + "/header", areaWidth, areaHeight, depth: 0);
        var footer = section.Footer is null ? null : measurer.Block(section.Footer, path + "/footer", areaWidth, areaHeight, depth: 0);

        measurer.RepeatedPage = null;
        var bodyHeight = areaHeight - (header?.Height ?? 0) - (footer?.Height ?? 0);
        MeasuredBlock? rest = new MeasuredStack
        {
            Path = path + "/content",
            Kind = "column",
            Width = areaWidth,
            Children = measurer.Blocks(section.Content, path + "/content", areaWidth, Math.Max(0, bodyHeight), depth: 0),
        };

        for (var first = true; rest is not null; first = false)
        {
            options.CancellationToken.ThrowIfCancellationRequested();
            if (pages.Count >= options.MaxPages)
            {
                diagnostics.Error(
                    "SPDF-LAY-010", path,
                    string.Create(CultureInfo.InvariantCulture, $"The document needs more than the {options.MaxPages} pages allowed."),
                    "Raise RenderOptions.MaxPages or shorten the document.", "LAY-005/R3");
                return false;
            }

            // Header and footer can differ between pages, so they are measured for each one.
            measurer.RepeatedPage = pages.Count + 1;
            if (!first)
            {
                header = section.Header is null ? null : measurer.Block(section.Header, path + "/header", areaWidth, areaHeight, depth: 0);
                footer = section.Footer is null ? null : measurer.Block(section.Footer, path + "/footer", areaWidth, areaHeight, depth: 0);
            }

            var (headerHeight, footerHeight) = (header?.Height ?? 0, footer?.Height ?? 0);
            var split = rest.Split(areaHeight - headerHeight - footerHeight, force: true);
            var body = (BoxFragment)split.First!.Place(margin.Left, margin.Top + headerHeight);
            pages.Add(new PageFragment
            {
                SectionIndex = index,
                Width = width,
                Height = height,
                Header = header is null ? [] : [header.Place(margin.Left, margin.Top)],
                Body = first && index > 0 && body.Children.Count > 0
                    ? [body.Children[0] with { BreakReason = BreakReason.Section }, .. body.Children.Skip(1)]
                    : body.Children,
                Footer = footer is null ? [] : [footer.Place(margin.Left, height - margin.Bottom - footerHeight)],
                Background = Layer(section.Background, path + "/background"),
                Foreground = Layer(section.Foreground, path + "/foreground"),
            });
            rest = split.Rest;
        }

        measurer.RepeatedPage = null;
        return true;

        // A layer covers the whole page. Like the header it is measured for each page.
        List<Fragment> Layer(BlockNode? node, string layerPath) => node is null
            ? []
            : [.. measurer.Layer(node, layerPath, width, height, depth: 0).Select(static block => block.Place(0, 0))];
    }

    private static (double Width, double Height, Spacing Margin) Geometry(
        PageSetup page,
        string path,
        BlockMeasurer measurer,
        DiagnosticBag diagnostics)
    {
        var (width, height) = (page.Size.Width.Points, page.Size.Height.Points);
        if (!(width is > 0 and <= BlockMeasurer.Limit) || !(height is > 0 and <= BlockMeasurer.Limit))
        {
            diagnostics.Error("SPDF-LAY-003", path + "/size", "The page size cannot be used.", "Use sides from above 0 to 14400 pt.");
            (width, height) = (PageSize.A4.Width.Points, PageSize.A4.Height.Points);
        }

        var edges = page.Margin;
        var margin = new Spacing(
            measurer.Size(edges.Top, path + "/margin"),
            measurer.Size(edges.Right, path + "/margin"),
            measurer.Size(edges.Bottom, path + "/margin"),
            measurer.Size(edges.Left, path + "/margin"));
        if (margin.Horizontal >= width || margin.Vertical >= height)
        {
            diagnostics.Error("SPDF-LAY-003", path + "/margin", "The margins leave no room on the page.", "Use smaller margins.");
            margin = default;
        }

        return (width, height, margin);
    }

    // The first part of every block of the body that has an identifier. Copies that a later page tags do not count.
    private static Dictionary<string, LinkAnchor> Anchors(List<PageFragment> pages, DocumentIds ids)
    {
        var wanted = ids.Blocks.ToDictionary(static pair => pair.Value, static pair => pair.Key, StringComparer.Ordinal);
        var anchors = new Dictionary<string, LinkAnchor>(StringComparer.Ordinal);
        for (var i = 0; i < pages.Count && wanted.Count > 0; i++)
        {
            foreach (var fragment in pages[i].Body.SelectMany(Tagged))
            {
                if (wanted.Remove(fragment.NodePath, out var id))
                {
                    anchors.Add(id, new LinkAnchor(fragment.NodePath, i, fragment.Bounds.X, fragment.Bounds.Y));
                }
            }
        }

        return anchors;
    }

    // Where each page number of the body ended up.
    private static Dictionary<string, int> PageNumbers(List<PageFragment> pages)
    {
        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < pages.Count; i++)
        {
            foreach (var text in pages[i].Body.SelectMany(Flatten).OfType<TextFragment>())
            {
                foreach (var span in text.Lines.SelectMany(static l => l.Spans).Where(static s => s.Source.IsPageNumber))
                {
                    numbers.TryAdd(span.Source.Path, i + 1);
                }
            }
        }

        return numbers;
    }

    private static void ReportOverflows(List<PageFragment> pages, DiagnosticBag diagnostics)
    {
        foreach (var page in pages)
        {
            var bottom = page.Height;
            foreach (var fragment in page.Header.Concat(page.Body).Concat(page.Footer).SelectMany(Flatten))
            {
                if (fragment.Overflow || fragment.Bounds.Y + fragment.Bounds.Height > bottom + MeasuredBlock.Tolerance)
                {
                    Report(fragment);
                }
            }

            // Layers may bleed off the page on purpose.
            foreach (var fragment in page.Background.Concat(page.Foreground).SelectMany(Flatten).Where(static f => f.Overflow))
            {
                Report(fragment);
            }
        }

        void Report(Fragment fragment) => diagnostics.Warning(
            "SPDF-LAY-001", fragment.NodePath, "The content does not fit its area.",
            "Make the content smaller or give it more room.");
    }

    private static IEnumerable<Fragment> Tagged(Fragment fragment) => fragment switch
    {
        BoxFragment { TaggedLater: true } => [],
        BoxFragment box => box.Children.SelectMany(Tagged).Prepend(box),
        _ => [fragment],
    };

    private static IEnumerable<Fragment> Flatten(Fragment fragment) => fragment is BoxFragment box
        ? box.Children.SelectMany(Flatten).Prepend(box)
        : [fragment];
}
