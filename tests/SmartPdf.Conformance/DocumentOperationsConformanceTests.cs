using System.Globalization;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Signatures;
using SmartPdf.Tests;
using SmartPdf.Tests.Showcase;
using SmartPdf.Tests.Signatures;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>Merge, split, extract and stamp against qpdf, pdftotext, MuPDF and pdfsig.</summary>
public sealed class DocumentOperationsConformanceTests
{
    // Forms in which real inputs come: as written, with compressed cross-references, and linearized.
    private static readonly string[]?[] Rewrites = [null, ["--object-streams=generate"], ["--linearize"]];

    [ValidatorFact("qpdf")]
    [Spec("DOC-004/R1")]
    [Spec("DOC-004/R4")]
    public void MergedShowcases_PassQpdf()
    {
        foreach (var rewrite in Rewrites)
        {
            var merged = Succeeded(PdfOperations.Merge([Rewritten(Invoice(), rewrite), Rewritten(Report(), rewrite)]));

            PdfValidators.AssertQpdfClean(merged);
            Assert.Equal(4, Open(merged).Pages.Count);
        }
    }

    [ValidatorFact("pdftotext")]
    [Spec("DOC-004/R1")]
    [Spec("DOC-004/R4")]
    public void MergedShowcases_ExtractExactlyTheTextOfTheirSources()
    {
        var expected = Text(Invoice()) + Text(Report());

        foreach (var rewrite in Rewrites[..2].Append(null))
        {
            var merged = Succeeded(PdfOperations.Merge([Rewritten(Invoice(), rewrite!), Rewritten(Report(), rewrite!)]));

            Assert.Equal(expected, Text(merged.Bytes));
        }
    }

    [ValidatorFact("mutool")]
    [Spec("DOC-004/R1")]
    [Spec("DOC-004/R4")]
    public void MergedShowcases_DrawLikeTheirSources()
    {
        var sources = new[] { Revision(Invoice()), Revision(Report()) };

        var merged = Succeeded(PdfOperations.Merge([.. sources.Select(static s => s.Bytes)]));

        for (var page = 1; page <= 4; page++)
        {
            var original = MuPdf.Render(sources[(page - 1) / 2], ((page - 1) % 2) + 1);
            Assert.Equal(0, MuPdf.Render(merged, page).DifferenceTo(original));
        }
    }

    [ValidatorFact("mutool")]
    [Spec("DOC-004/R1")]
    public void MergedForms_DrawLikeTheirSources()
    {
        var form = Rendered(Pdf.Render(new SmartPdf.Core.Model.PdfDocument
        {
            Title = "Form",
            Language = "en",
            Sections =
            [
                new Section
                {
                    Content =
                    [
                        new TextField("name") { Label = "Name", Value = "Grace Hopper" },
                        new CheckBox("agree") { Label = "Agree", Checked = true },
                        new Dropdown("size") { Label = "Size", Options = ["Small", "Large"], Selected = "Large" },
                    ],
                },
            ],
        }));

        var merged = Succeeded(PdfOperations.Merge([form]));

        PdfValidators.AssertQpdfClean(merged);
        var difference = MuPdf.Render(merged).DifferenceTo(MuPdf.Render(Revision(form)));
        Assert.True(difference < 50, $"{difference} pixels differ.");
    }

    [ValidatorFact("qpdf")]
    [Spec("DOC-004/R2")]
    [Spec("DOC-004/R4")]
    public void SplitAndExtractedPages_PassQpdf()
    {
        foreach (var rewrite in Rewrites)
        {
            var merged = Succeeded(PdfOperations.Merge([Rewritten(Invoice(), rewrite), Rewritten(Report(), rewrite)]));

            var split = PdfOperations.Split(Rewritten(merged.Bytes, rewrite));
            var extracted = Succeeded(PdfOperations.ExtractPages(Rewritten(merged.Bytes, rewrite), [4, 1]));

            Assert.True(split.Succeeded);
            Assert.Equal(4, split.Pages.Count);
            foreach (var page in split.Pages)
            {
                PdfValidators.AssertQpdfClean(Succeeded(page));
            }

            PdfValidators.AssertQpdfClean(extracted);
        }
    }

    [ValidatorFact("pdftotext")]
    [Spec("DOC-004/R2")]
    [Spec("DOC-004/R4")]
    public void SplitAndExtractedPages_ExtractTheTextOfThosePages()
    {
        var merged = Succeeded(PdfOperations.Merge([Invoice(), Report()])).Bytes;
        var pages = Text(merged).Split('\f', StringSplitOptions.RemoveEmptyEntries);

        var split = PdfOperations.Split(merged);
        var extracted = Succeeded(PdfOperations.ExtractPages(merged, [4, 1]));

        Assert.Equal(pages.Select(static p => p + "\f"), split.Pages.Select(static page => Text(page.Pdf)));
        Assert.Equal($"{pages[3]}\f{pages[0]}\f", Text(extracted.Bytes));
    }

    [ValidatorFact("mutool")]
    [Spec("DOC-004/R2")]
    [Spec("DOC-004/R4")]
    public void SplitAndExtractedPages_DrawLikeTheirSources()
    {
        var merged = Succeeded(PdfOperations.Merge([Invoice(), Report()]));

        var split = PdfOperations.Split(merged.Bytes);
        var extracted = Succeeded(PdfOperations.ExtractPages(merged.Bytes, [4, 1]));

        for (var page = 1; page <= 4; page++)
        {
            Assert.Equal(0, MuPdf.Render(Succeeded(split.Pages[page - 1])).DifferenceTo(MuPdf.Render(merged, page)));
        }

        Assert.Equal(0, MuPdf.Render(extracted, 1).DifferenceTo(MuPdf.Render(merged, 4)));
        Assert.Equal(0, MuPdf.Render(extracted, 2).DifferenceTo(MuPdf.Render(merged, 1)));
    }

    [ValidatorFact("qpdf")]
    [Spec("DOC-004/R3")]
    [Spec("DOC-004/R4")]
    public void StampedInvoice_PassesQpdf()
    {
        foreach (var rewrite in Rewrites)
        {
            foreach (var layer in new[] { StampLayer.Foreground, StampLayer.Background })
            {
                var stamped = Succeeded(Stamp(Rewritten(Invoice(), rewrite), layer));

                PdfValidators.AssertQpdfClean(stamped);
            }
        }
    }

    [ValidatorFact("pdftotext")]
    [Spec("DOC-004/R3")]
    [Spec("DOC-004/R4")]
    public void StampedInvoice_ExtractsItsTextAndTheStamp()
    {
        var original = Text(Invoice()).Split('\f', StringSplitOptions.RemoveEmptyEntries);

        var pages = Text(Succeeded(Stamp(Invoice())).Bytes).Split('\f', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(2, pages.Length);
        for (var i = 0; i < pages.Length; i++)
        {
            Assert.StartsWith(original[i], pages[i], StringComparison.Ordinal);
            var stamp = pages[i][original[i].Length..];
            // pdftotext breaks turned text into runs.
            Assert.Contains("CONFIDENTIAL", stamp.ReplaceLineEndings(string.Empty), StringComparison.Ordinal);
            Assert.Contains($"Stamped Page {i + 1} of 2", stamp, StringComparison.Ordinal);
        }
    }

    [ValidatorFact("mutool")]
    [Spec("DOC-004/R3")]
    [Spec("DOC-004/R4")]
    public void StampedInvoice_ShowsATranslucentWatermarkOverThePage()
    {
        var original = Revision(Invoice());

        var stamped = Succeeded(Stamp(Invoice()));

        for (var page = 1; page <= 2; page++)
        {
            var difference = MuPdf.Render(stamped, page).DifferenceTo(MuPdf.Render(original, page));

            // The watermark and footer cover a few percent of the page and leave the rest as it was.
            Assert.InRange(difference, 3_000, 60_000);
        }

        SaveArtifact(stamped, "smartpdf-stamped-page-1.png");
    }

    [ValidatorFact("mutool")]
    [Spec("DOC-004/R3")]
    public void BackgroundStamp_IsHiddenByOpaqueContentAndShowsElsewhere()
    {
        // The page paints a black square in its lower left quarter.
        var page = Page("0 g 0 0 100 100 re f", "/MediaBox [0 0 200 200]");
        var red = new Box([]) { Style = new BoxStyle { Background = Color.Rgb(255, 0, 0) } };

        var behind = MuPdf.Render(Succeeded(Pdf.Stamp(page, red, new StampOptions { Layer = StampLayer.Background })));
        var above = MuPdf.Render(Succeeded(Pdf.Stamp(page, red)));

        Assert.Equal((0, 0, 0), behind.At(50, 50));
        Assert.Equal((255, 0, 0), behind.At(150, 150));
        Assert.Equal((255, 0, 0), above.At(50, 50));
    }

    [ValidatorFact("mutool")]
    [Spec("DOC-004/R3")]
    public void Stamp_FollowsRotationAndCropBoxAndIgnoresLeftoverState()
    {
        var badge = new Positioned(new Box([]) { Style = new BoxStyle { Background = Color.Rgb(0, 0, 255) } })
        {
            X = 10,
            Y = 10,
            Width = 40,
            Height = 20,
        };
        foreach (var rotate in new[] { 0, 90, 180, 270 })
        {
            // The content leaves a shrinking transformation behind, and one q open and one Q too many.
            var page = Page(
                "Q q 0.1 0 0 0.1 0 0 cm", $"/MediaBox [0 0 300 400] /CropBox [20 30 220 330] /Rotate {rotate}");
            var height = rotate is 90 or 270 ? 200 : 300;

            var stamped = Succeeded(Pdf.Stamp(page, badge));

            PdfValidators.AssertQpdfClean(stamped);
            var shown = MuPdf.Render(stamped);
            Assert.Equal((0, 0, 255), shown.At(12, height - 12));
            Assert.Equal((0, 0, 255), shown.At(48, height - 28));
            Assert.Equal((255, 255, 255), shown.At(8, height - 12));
            Assert.Equal((255, 255, 255), shown.At(52, height - 12));
            Assert.Equal((255, 255, 255), shown.At(12, height - 32));
        }
    }

    [ValidatorFact("pdfsig")]
    [Spec("DOC-004/R4")]
    public void ResultsOfEveryOperation_CanBeSigned()
    {
        var merged = Succeeded(PdfOperations.Merge([Invoice(), Report()]));
        var results = new[]
        {
            merged,
            Succeeded(Stamp(Invoice())),
            Succeeded(Stamp(Rewritten(Invoice(), ["--object-streams=generate"]))),
            Succeeded(PdfOperations.ExtractPages(merged.Bytes, [4, 1])),
            Succeeded(PdfOperations.Split(merged.Bytes).Pages[2]),
        };

        foreach (var result in results)
        {
            var signed = PdfSigner.Sign(result, TestCertificates.Rsa, new SignatureOptions
            {
                SigningTime = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero),
            });

            PdfValidators.AssertQpdfClean(signed);
            PdfValidators.WithFile(signed, static path =>
            {
                var (_, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdfsig"), "-nocert", path);
                Assert.True(output.Contains("Signature is Valid.", StringComparison.Ordinal), output + error);
                Assert.Contains("Total document signed", output, StringComparison.Ordinal);
            });
        }
    }

    private static OperationResult Stamp(ReadOnlyMemory<byte> pdf, StampLayer layer = StampLayer.Foreground) => Pdf.Stamp(
        pdf,
        static (page, count) => new Column(
        [
            new Positioned(new Paragraph("CONFIDENTIAL")
            {
                Style = new TextStyle { FontSize = 64, Weight = FontWeight.Bold, Color = Color.Parse("#DC262655") },
            })
            {
                Anchor = Anchor.Center, Rotation = -40, Width = 480,
            },
            new Positioned(new Paragraph($"Stamped Page {page} of {count}")
            {
                Style = new TextStyle { FontSize = 8, Color = Color.Parse("#DC2626") },
            })
            {
                Anchor = Anchor.BottomRight, X = 24, Y = 16, Width = 100,
            },
        ]),
        new StampOptions { Layer = layer });

    private static ReadOnlyMemory<byte> Invoice() =>
        Rendered(SmartPdfRenderer.Render(InvoiceShowcase.Create(), InvoiceShowcase.Options));

    private static ReadOnlyMemory<byte> Report() => Rendered(SmartPdfRenderer.RenderJson(
        File.ReadAllText(Path.Combine(RepositoryLayout.Root, "tests", "corpus", "executive-report.json")),
        InvoiceShowcase.Options));

    private static ReadOnlyMemory<byte> Rendered(RenderResult result)
    {
        Assert.Empty(result.Diagnostics);
        return result.Pdf;
    }

    private static CosRevision Succeeded(OperationResult result)
    {
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(static d => $"{d.Code} {d.Message}")));
        return result.Revision!;
    }

    private static CosDocument Open(CosRevision revision)
    {
        Assert.True(CosReader.TryOpen(revision.Bytes, out var document, out var error), error);
        return document;
    }

    // The validator helpers take a revision; only its bytes are used.
    private static CosRevision Revision(ReadOnlyMemory<byte> pdf) => new(pdf, 0, 0, [], []);

    private static byte[] Page(string content, string entries)
    {
        var writer = new CosWriter();
        var catalog = writer.Reserve();
        var pages = writer.Reserve();
        var page = writer.Reserve();
        var stream = writer.WriteObject(new CosStream(System.Text.Encoding.ASCII.GetBytes(content)));
        var dictionary = new CosDictionary { ["Type"] = new CosName("Page"), ["Parent"] = pages, ["Contents"] = stream };
        var parts = entries.Split('/', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            var tokens = part.Split([' ', '[', ']'], StringSplitOptions.RemoveEmptyEntries);
            var numbers = tokens[1..].Select(static t => (CosObject)new CosInteger(int.Parse(t, CultureInfo.InvariantCulture))).ToArray();
            dictionary[tokens[0]] = numbers.Length == 1 ? numbers[0] : new CosArray(numbers);
        }

        writer.WriteObject(page, dictionary);
        writer.WriteObject(pages, new CosDictionary { ["Type"] = new CosName("Pages"), ["Kids"] = new CosArray { page }, ["Count"] = new CosInteger(1) });
        writer.WriteObject(catalog, new CosDictionary { ["Type"] = new CosName("Catalog"), ["Pages"] = pages });
        return writer.Finish(new CosDictionary { ["Root"] = catalog }).Bytes.ToArray();
    }

    private static string Text(ReadOnlyMemory<byte> pdf)
    {
        var text = string.Empty;
        PdfValidators.WithFile(Revision(pdf), path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", "-raw", path, "-");
            Assert.True(exitCode == 0 && error.Length == 0, error);
            text = output;
        });
        return text;
    }

    private static ReadOnlyMemory<byte> Rewritten(ReadOnlyMemory<byte> pdf, string[]? arguments)
    {
        if (arguments is null)
        {
            return pdf;
        }

        var result = ReadOnlyMemory<byte>.Empty;
        PdfValidators.WithFile(Revision(pdf), path =>
        {
            var output = path + ".rewritten.pdf";
            try
            {
                var (exitCode, stdOut, stdErr) = ValidatorToolchain.Run(PdfValidators.Tool("qpdf"), [.. arguments, path, output]);
                Assert.True(exitCode == 0, stdOut + stdErr);
                result = File.ReadAllBytes(output);
            }
            finally
            {
                File.Delete(output);
            }
        });
        return result;
    }

    // For looking at a result; set SMARTPDF_ARTIFACTS to a directory to keep the picture.
    private static void SaveArtifact(CosRevision revision, string name)
    {
        if (Environment.GetEnvironmentVariable("SMARTPDF_ARTIFACTS") is not { Length: > 0 } directory)
        {
            return;
        }

        PdfValidators.WithFile(revision, path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(
                PdfValidators.Tool("mutool"), "draw", "-q", "-N", "-r", "150", "-o", Path.Combine(directory, name), path, "1");
            Assert.True(exitCode == 0 && error.Length == 0, output + error);
        });
    }
}
