using SmartPdf;
using SmartPdf.Core.Model;
using SmartPdf.EInvoice;

namespace SmartPdf.Gallery;

internal static class Program
{
    public static int Main(string[] args)
    {
        var outputDir = args is ["--out", var dir]
            ? Path.GetFullPath(dir)
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "output"));
        Directory.CreateDirectory(outputDir);

        var (invoiceDoc, eInvoice) = InvoiceWithZugferdSample.Create();
        var invoiceBytes = Save("01-invoice-zugferd-qr.pdf", invoiceDoc.Render(), outputDir);

        var reportJsonPath = FindRepoFile("samples/playground/Presets/executive-report.json");
        var reportBytes = Save("02-executive-report.pdf", Pdf.RenderJson(File.ReadAllText(reportJsonPath)), outputDir);

        Save("03-watermarked-letterhead.pdf", LetterheadSample.Create().Render(), outputDir);
        Save("04-interactive-acroform.pdf", AcroFormSample.Create().Render(), outputDir);

        var merged = Pdf.Merge(invoiceBytes, reportBytes);
        var stamped = Pdf.Stamp(
            merged.Pdf,
            (page, count) => new Positioned(
                new Paragraph($"COPY · Page {page} of {count}")
                {
                    Style = new TextStyle { FontSize = 8, Color = Color.Parse("#64748B") },
                })
            {
                Anchor = Anchor.BottomRight, X = 28, Y = 16, Width = 110,
            });
        SaveBytes("05-merged-stamped-bundle.pdf", stamped.Pdf, stamped.Diagnostics.Count, outputDir);

        var xml = CiiXmlWriter.Write(eInvoice);
        var attached = Pdf.AttachFacturX(reportBytes, xml.Xml, FacturXConformanceLevel.EN16931);
        var readBack = Pdf.ReadFacturX(attached.Pdf);
        var pdfA3bIssues = Pdf.CheckPdfA3b(attached.Pdf);
        if (!attached.Succeeded || !readBack.Succeeded || pdfA3bIssues.Count > 0)
        {
            Console.Error.WriteLine("AttachFacturX round-trip check failed.");
            return 1;
        }

        SaveBytes("06-existing-pdf-facturx.pdf", attached.Pdf, attached.Diagnostics.Count, outputDir);
        Save("07-project-timeline-gantt.pdf", TimelineGanttSample.Create().Render(), outputDir);
        Console.WriteLine($"All 7 showcase PDFs written to {outputDir}");
        return 0;
    }

    private static ReadOnlyMemory<byte> Save(string fileName, SmartPdf.Core.Layout.RenderResult result, string outputDir)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"{fileName} failed: {string.Join("; ", result.Diagnostics.Select(static d => $"{d.Code}: {d.Message}"))}");
        }

        SaveBytes(fileName, result.Pdf, result.Diagnostics.Count, outputDir);
        return result.Pdf;
    }

    private static void SaveBytes(string fileName, ReadOnlyMemory<byte> pdf, int diagnostics, string outputDir)
    {
        var path = Path.Combine(outputDir, fileName);
        File.WriteAllBytes(path, pdf.Span);
        Console.WriteLine($"  {fileName,-34} {pdf.Length,8:N0} bytes  ({diagnostics} diagnostics)");
    }

    private static string FindRepoFile(string relativePath)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"Could not locate {relativePath} above {AppContext.BaseDirectory}.");
    }
}
