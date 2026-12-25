using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Conformance;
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

    /// <summary>Makes an existing PDF a PDF/A-3b Factur-X invoice by attaching the invoice XML.</summary>
    /// <param name="existingPdf">The invoice PDF. It is not changed.</param>
    /// <param name="invoiceXml">The Cross Industry Invoice XML. It is embedded as it is and not checked.</param>
    /// <param name="level">The profile the XML follows.</param>
    /// <param name="options">Attachment name, metadata values and checks.</param>
    /// <returns>
    /// The hybrid invoice. No PDF if an input cannot be used; a PDF with <see cref="OperationResult.Succeeded"/> false
    /// if it is not PDF/A-3b, for example because the source does not embed its fonts.
    /// </returns>
    public static OperationResult AttachFacturX(
        ReadOnlyMemory<byte> existingPdf,
        ReadOnlyMemory<byte> invoiceXml,
        FacturXConformanceLevel level = FacturXConformanceLevel.EN16931,
        AttachFacturXOptions? options = null)
    {
        options ??= new AttachFacturXOptions();
        var problems = new List<Diagnostic>();
        var name = options.DocumentFileName
            ?? (level == FacturXConformanceLevel.XRechnung ? "xrechnung.xml" : "factur-x.xml");
        var identification = new FacturXIdentification(
            name,
            FacturXLevels.Name(level),
            options.Version ?? (level == FacturXConformanceLevel.XRechnung ? "3.0" : "1.0"),
            options.DocumentType ?? "INVOICE");
        if (string.IsNullOrWhiteSpace(name) || name.Any(static c => c is '/' or '\\' || char.IsControl(c)))
        {
            problems.Add(FacturXProblems.BadFileName(name));
        }

        if (identification.ConformanceLevel is null)
        {
            problems.Add(FacturXProblems.BadValue("/level", "conformance level"));
        }

        if (string.IsNullOrWhiteSpace(identification.Version))
        {
            problems.Add(FacturXProblems.BadValue("/options/version", "version"));
        }

        if (string.IsNullOrWhiteSpace(identification.DocumentType))
        {
            problems.Add(FacturXProblems.BadValue("/options/documentType", "document type"));
        }

        if (invoiceXml.IsEmpty)
        {
            problems.Add(FacturXProblems.NoXml());
        }

        if (Open(existingPdf, "/pdf", problems) is not { } source || problems.Count > 0)
        {
            return Failed(problems);
        }

        if (source.IsSigned)
        {
            problems.Add(OperationProblems.SignaturesInvalidated(source.Path));
        }

        // Without invoice lines the XML is data about the invoice; with them it is the invoice in another form.
        var relationship = level is FacturXConformanceLevel.Minimum or FacturXConformanceLevel.BasicWL ? "Data" : "Alternative";
        var invoice = new EmbeddedFile(name, "text/xml", relationship, invoiceXml);
        var result = Write(
            () => FacturXAttacher.Attach(source, invoice, identification, options.FixLinkAnnotationPrintFlags, problems),
            "/pdf",
            problems);
        return options.ValidatePdfA3b && result.Revision is not null
            ? new OperationResult
            {
                Pdf = result.Pdf,
                Revision = result.Revision,
                Diagnostics = [.. result.Diagnostics, .. CheckPdfA3b(result.Pdf)],
            }
            : result;
    }

    /// <summary>Reads the invoice XML of a Factur-X (ZUGFeRD 2.1 or later) PDF.</summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The profile, the file name and the XML.</returns>
    public static FacturXReadResult ReadFacturX(ReadOnlyMemory<byte> pdf)
    {
        var problems = new List<Diagnostic>();
        if (Open(pdf, "/pdf", problems) is not { } source)
        {
            return new FacturXReadResult { Diagnostics = [.. problems] };
        }

        var (name, fileName, xml) = FacturXReader.Read(source, problems);
        var level = FacturXLevels.Parse(name);
        if (level is null && !xml.IsEmpty)
        {
            problems.Add(FacturXProblems.UnknownLevel(name));
        }

        return new FacturXReadResult { Profile = level, FileName = fileName, Xml = xml, Diagnostics = [.. problems] };
    }

    /// <summary>
    /// Looks for the usual reasons why an existing PDF is not PDF/A-3b. It is not a full validator: a clean result does
    /// not replace one such as veraPDF.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The errors found; empty if there are none.</returns>
    public static NodeList<Diagnostic> CheckPdfA3b(ReadOnlyMemory<byte> pdf)
    {
        if (CosReader.TryOpen(pdf, out var document, out var error))
        {
            return [.. PdfA3bInspection.Check(pdf, document)];
        }

        return
        [
            error == CosReader.EncryptedError
                ? PdfA3bProblems.Encrypted()
                : OperationProblems.CannotOpen("/pdf", error),
        ];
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
