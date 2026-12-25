using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>
/// Builds new PDFs from existing, unencrypted ones. A file that cannot be used gives a diagnostic, not an exception.
/// </summary>
public static partial class PdfOperations
{
    /// <summary>Appends the pages of several PDFs, with their links and bookmarks.</summary>
    /// <param name="pdfs">The files, in order. They are not changed.</param>
    /// <returns>The merged PDF, or no PDF if one of the files cannot be used.</returns>
    public static OperationResult Merge(IReadOnlyList<ReadOnlyMemory<byte>> pdfs)
    {
        ArgumentNullException.ThrowIfNull(pdfs);
        var problems = new List<Diagnostic>();
        var pages = new List<SelectedPage>();
        for (var i = 0; i < pdfs.Count; i++)
        {
            if (Open(pdfs[i], string.Create(CultureInfo.InvariantCulture, $"/pdfs/{i}"), problems) is { } source)
            {
                pages.AddRange(Enumerable.Range(0, source.Document.Pages.Count).Select(page => new SelectedPage(source, page)));
            }
        }

        if (pdfs.Count == 0)
        {
            problems.Add(OperationProblems.NoPages("/pdfs"));
        }

        return problems.Count > 0 ? Failed(problems) : Assemble(pages, "/pdfs", problems);
    }

    /// <summary>Splits a PDF into one PDF per page, each with only what its page needs.</summary>
    /// <param name="pdf">The file. It is not changed.</param>
    /// <returns>The single-page PDFs in page order.</returns>
    public static SplitResult Split(ReadOnlyMemory<byte> pdf)
    {
        var problems = new List<Diagnostic>();
        if (Open(pdf, "/pdf", problems) is not { } source)
        {
            return new SplitResult { Diagnostics = [.. problems.Distinct()] };
        }

        var results = new List<OperationResult>();
        long length = 0;
        for (var i = 0; i < source.Document.Pages.Count; i++)
        {
            var result = Assemble([new SelectedPage(source, i)], "/pdf", new List<Diagnostic>());
            problems.AddRange(result.Diagnostics);
            results.Add(result);
            length += result.Pdf.Length;
            if (length > CosLimits.MaxOutputLength)
            {
                problems.Add(OperationProblems.TooLarge("/pdf", "The pages add up to too much data."));
                break;
            }
        }

        return new SplitResult { Pages = [.. results], Diagnostics = [.. problems.Distinct()] };
    }

    /// <summary>Extracts, reorders or repeats pages.</summary>
    /// <param name="pdf">The file. It is not changed.</param>
    /// <param name="pageNumbers">The 1-based numbers of the pages, in the order wanted.</param>
    /// <returns>The new PDF, or no PDF if a number is outside the document.</returns>
    public static OperationResult ExtractPages(ReadOnlyMemory<byte> pdf, IReadOnlyList<int> pageNumbers)
    {
        ArgumentNullException.ThrowIfNull(pageNumbers);
        var problems = new List<Diagnostic>();
        if (Open(pdf, "/pdf", problems) is not { } source)
        {
            return Failed(problems);
        }

        CheckPageNumbers(pageNumbers, source.Document.Pages.Count, "/pageNumbers", problems);
        if (pageNumbers.Count == 0)
        {
            problems.Add(OperationProblems.NoPages("/pageNumbers"));
        }

        return problems.Count > 0
            ? Failed(problems)
            : Assemble([.. pageNumbers.Select(number => new SelectedPage(source, number - 1))], "/pdf", problems);
    }

    /// <summary>Stamps the same overlay, such as a watermark or a footer, on the pages of a PDF.</summary>
    /// <param name="pdf">The file. It is not changed.</param>
    /// <param name="overlay">A block laid out on the visible area of each page, without margins.</param>
    /// <param name="options">Layer, pages and resources; by default every page is stamped on top.</param>
    /// <param name="renderOptions">Host settings for the layout of the overlay, such as the default fonts.</param>
    /// <returns>The stamped PDF.</returns>
    public static OperationResult Stamp(
        ReadOnlyMemory<byte> pdf,
        BlockNode overlay,
        StampOptions? options = null,
        RenderOptions? renderOptions = null)
    {
        ArgumentNullException.ThrowIfNull(overlay);
        return Stamp(pdf, (_, _) => overlay, options, renderOptions);
    }

    /// <summary>Stamps an overlay that differs from page to page.</summary>
    /// <param name="pdf">The file. It is not changed.</param>
    /// <param name="overlayFactory">
    /// Gives the overlay for a 1-based page number and the page count, or <c>null</c> to leave the page alone.
    /// </param>
    /// <param name="options">Layer, pages and resources; by default every page is stamped on top.</param>
    /// <param name="renderOptions">Host settings for the layout of the overlay, such as the default fonts.</param>
    /// <returns>The stamped PDF.</returns>
    public static OperationResult Stamp(
        ReadOnlyMemory<byte> pdf,
        Func<int, int, BlockNode?> overlayFactory,
        StampOptions? options = null,
        RenderOptions? renderOptions = null)
    {
        ArgumentNullException.ThrowIfNull(overlayFactory);
        options ??= new StampOptions();
        renderOptions ??= new RenderOptions();
        var problems = new List<Diagnostic>();
        if (Open(pdf, "/pdf", problems) is not { } source)
        {
            return Failed(problems);
        }

        var count = source.Document.Pages.Count;
        CheckPageNumbers(options.Pages ?? [], count, "/options/pages", problems);
        if (problems.Count > 0)
        {
            return Failed(problems);
        }

        // One document with a page for every source page: page numbers come out right and fonts are embedded once.
        var rendered = SmartPdfRenderer.Render(
            Overlay(source, overlayFactory, options, problems), renderOptions with { Encryption = null });
        problems.AddRange(rendered.Diagnostics.Select(static d => d with { Path = OverlayPath().Replace(d.Path, "/overlay") }));
        if (rendered.Pdf.IsEmpty)
        {
            return Failed(problems);
        }

        if (!CosReader.TryOpen(rendered.Pdf, out var stamps, out var error) || stamps.Pages.Count != count)
        {
            problems.Add(OperationProblems.TooLarge("/overlay", error ?? "The overlay does not fit on one page each."));
            return Failed(problems);
        }

        return Write(
            () => PageStamper.Stamp(
                source, new SourceDocument(stamps, "/overlay"), options.Layer == StampLayer.Background, renderOptions.Encryption, problems),
            "/pdf",
            problems);
    }

    private static PdfDocument Overlay(
        SourceDocument source,
        Func<int, int, BlockNode?> overlayFactory,
        StampOptions options,
        List<Diagnostic> problems)
    {
        var count = source.Document.Pages.Count;
        var selected = options.Pages?.ToHashSet();
        var sections = source.Document.Pages.Select((page, i) =>
        {
            var box = PageCopy.VisibleBox(source, page, problems);
            var turned = page.Rotate is 90 or 270;
            return new Section
            {
                Page = new PageSetup
                {
                    Size = new PageSize
                    {
                        Width = turned ? box.Height : box.Width,
                        Height = turned ? box.Width : box.Height,
                    },
                    Margin = Edges.All(0),
                },
                Foreground = selected?.Contains(i + 1) != false ? overlayFactory(i + 1, count) : null,
            };
        }).ToArray();
        return new PdfDocument { Title = "Stamp", Language = "en", Resources = options.Resources, Sections = [.. sections] };
    }

    private static SourceDocument? Open(ReadOnlyMemory<byte> pdf, string path, List<Diagnostic> problems)
    {
        if (!CosReader.TryOpen(pdf, out var document, out var error))
        {
            problems.Add(OperationProblems.CannotOpen(path, error));
        }
        else if (document.Pages.Count == 0)
        {
            problems.Add(OperationProblems.NoPages(path));
        }
        else
        {
            return new SourceDocument(document, path);
        }

        return null;
    }

    private static void CheckPageNumbers(IReadOnlyList<int> numbers, int count, string path, List<Diagnostic> problems)
    {
        for (var i = 0; i < numbers.Count; i++)
        {
            if (numbers[i] < 1 || numbers[i] > count)
            {
                problems.Add(OperationProblems.PageOutOfRange(string.Create(CultureInfo.InvariantCulture, $"{path}/{i}"), numbers[i], count));
            }
        }
    }

    private static OperationResult Assemble(IReadOnlyList<SelectedPage> pages, string path, List<Diagnostic> problems) =>
        Write(() => PageAssembler.Assemble(pages, problems), path, problems);

    private static OperationResult Write(Func<CosRevision> write, string path, List<Diagnostic> problems)
    {
        CosRevision revision;
        try
        {
            revision = write();
        }
        catch (CosFormatException e)
        {
            problems.Add(OperationProblems.TooLarge(path, e.Message));
            return Failed(problems);
        }

        return new OperationResult { Pdf = revision.Bytes, Revision = revision, Diagnostics = [.. problems.Distinct()] };
    }

    private static OperationResult Failed(List<Diagnostic> problems) => new() { Diagnostics = [.. problems.Distinct()] };

    [GeneratedRegex(@"^/sections/\d+/foreground")]
    private static partial Regex OverlayPath();
}
