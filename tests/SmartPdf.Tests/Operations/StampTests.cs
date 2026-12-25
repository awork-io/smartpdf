using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Signatures;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Signatures;
using Xunit;
using static SmartPdf.Tests.Operations.OperationDocuments;

namespace SmartPdf.Tests.Operations;

public sealed class StampTests
{
    private static readonly string[] Words = ["One", "Two", "Three"];

    private static readonly Positioned Mark = new(new Paragraph("MARK")) { Anchor = Anchor.Center, Rotation = -45 };

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_PaintsTheOverlayOnEveryPageWithItsNumbers()
    {
        var source = Pages("One", "Two", "Three");

        var factory = Pdf.Stamp(source, static (page, count) => new Paragraph($"Stamp {page}/{count}"));
        var fields = Pdf.Stamp(source, new Paragraph(["Field ", new PageNumber(), "/", new PageCount()]));

        Assert.Empty(factory.Diagnostics);
        AssertEachPage(Texts(Succeeded(factory)), "Stamp");
        AssertEachPage(Texts(Succeeded(fields)), "Field");

        static void AssertEachPage(string[] texts, string word)
        {
            Assert.Equal(3, texts.Length);
            foreach (var (text, i) in texts.Select(static (text, i) => (text, i)))
            {
                Assert.Contains($"{word} {i + 1}/3", text, StringComparison.Ordinal);
                Assert.Contains(Words[i], text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_AddsOneFormPerPageAndSharesItsFonts()
    {
        var pdf = Succeeded(Pdf.Stamp(Pages("One", "Two"), Mark));

        var document = Open(pdf);
        var forms = document.Pages.Select(page => Dictionary(document, Dictionary(document, page.Resources, "XObject"), "SpStamp1")).ToArray();
        Assert.All(forms, form =>
        {
            Assert.Equal(new CosName("Form"), form["Subtype"]);
            Assert.True(form.ContainsKey("Resources"));
            Assert.Equal(4, Array(document, form, "BBox").Count);
        });
        Assert.Equal(Dictionary(document, forms[0], "Resources")["Font"].ToString(), Dictionary(document, forms[1], "Resources")["Font"].ToString());
        Assert.Equal(
            Dictionary(document, Dictionary(document, forms[0], "Resources"), "Font")["F1"],
            Dictionary(document, Dictionary(document, forms[1], "Resources"), "Font")["F1"]);
    }

    [Theory]
    [InlineData(StampLayer.Foreground)]
    [InlineData(StampLayer.Background)]
    [Spec("DOC-004/R3")]
    public void Stamp_WrapsThePageContentAndPaintsOnTheChosenSide(StampLayer layer)
    {
        var source = HandWrittenPdfs.Page("1 0 0 rg 10 10 50 50 re f");

        var pdf = Succeeded(Pdf.Stamp(source, Mark, new StampOptions { Layer = layer }));

        var content = PageContent(Open(pdf), 0);
        var page = content.IndexOf("q\n1 0 0 rg 10 10 50 50 re f\nQ", StringComparison.Ordinal);
        var stamp = content.IndexOf("/Artifact BMC\nq\n1 0 0 1 0 0 cm\n/SpStamp1 Do\nQ\nEMC", StringComparison.Ordinal);
        Assert.True(page >= 0 && stamp >= 0, content);
        Assert.Equal(layer == StampLayer.Background, stamp < page);
    }

    [Theory]
    [InlineData("0", "1 0 0 1 10 20", 180, 260)]
    [InlineData("90", "0 1 -1 0 190 20", 260, 180)]
    [InlineData("180", "-1 0 0 -1 190 280", 180, 260)]
    [InlineData("270", "0 -1 1 0 10 280", 260, 180)]
    [InlineData("-90", "0 -1 1 0 10 280", 260, 180)]
    [Spec("DOC-004/R3")]
    public void Stamp_UsesTheVisibleSizeAndTurnsWithThePage(string rotate, string matrix, double width, double height)
    {
        var source = HandWrittenPdfs.Page("", $"/MediaBox [0 0 200 300] /CropBox [10 20 190 280] /Rotate {rotate}");

        var document = Open(Succeeded(Pdf.Stamp(source, Mark)));

        Assert.Contains($"{matrix} cm\n/SpStamp1 Do", PageContent(document, 0), StringComparison.Ordinal);
        var form = Dictionary(document, Dictionary(document, document.Pages[0].Resources, "XObject"), "SpStamp1");
        var box = Array(document, form, "BBox").Select(static v => v switch
        {
            CosInteger integer => integer.Value,
            CosReal real => real.Value,
            _ => double.NaN,
        });
        Assert.Equal([0, 0, width, height], box);
    }

    [Theory]
    [InlineData("q q 2 0 0 2 0 0 cm", 1, 3)]
    [InlineData("Q Q 0 0 m", 3, 1)]
    [InlineData("q (Q Q \\) Q) Tj % Q Q\nBI /W 1 /H 1 ID  Q Q  EI <51> Tj << /q /Q >> Q", 1, 1)]
    [Spec("DOC-004/R3")]
    public void Stamp_IsolatesContentThatLeavesTheGraphicsStateUnbalanced(string content, int saves, int restores)
    {
        var document = Open(Succeeded(Pdf.Stamp(HandWrittenPdfs.Page(content), Mark)));

        var painted = PageContent(document, 0);
        var expected = $"{string.Concat(Enumerable.Repeat("q\n", saves))}{content}\n{string.Concat(Enumerable.Repeat("Q\n", restores))}/Artifact";
        Assert.StartsWith(expected, painted, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_KeepsTheRestOfTheDocument()
    {
        var source = Pdf.Render(new PdfDocument
        {
            Title = "Keep",
            Language = "de-DE",
            Conformance = [SmartPdf.Core.Conformance.ConformanceProfile.PdfA3b, SmartPdf.Core.Conformance.ConformanceProfile.PdfUA1],
            Resources = [new("data", ResourceSource.Inline("a,b"u8.ToArray()))],
            Attachments =
            [
                new Attachment("data") { Name = "data.csv", MimeType = "text/csv", Relationship = AttachmentRelationship.Data },
            ],
            Sections =
            [
                new Section
                {
                    Content =
                    [
                        new Heading(1, "Start"),
                        new Paragraph([new Link("later") { TargetId = "later" }]),
                        new TextField("name") { Label = "Name", Value = "Ada" },
                        new PageBreak(),
                        new Paragraph("Later") { Id = "later" },
                    ],
                },
            ],
        });
        Assert.Empty(source.Diagnostics);

        var result = Pdf.Stamp(source.Pdf, Mark);

        var pdf = Succeeded(result);
        Assert.Empty(result.Diagnostics);
        var before = Open(source.Pdf);
        var document = Open(pdf);
        Assert.Equal(
            before.Root.Select(static e => e.Key.ToString()).Order(),
            document.Root.Select(static e => e.Key.ToString()).Order());
        Assert.Equal("Start@1", Outlines(document));
        Assert.Single(Array(document, Dictionary(document, document.Root, "AcroForm"), "Fields"));
        Assert.Equal(2, Annotations(document, 0).Length);
        Assert.Equal(1, TargetPage(document, Dictionary(document, Annotations(document, 0)[0], "A")["D"]));
        Assert.Equal(document.Pages[0].Reference, Annotations(document, 0)[1]["P"]);
        Assert.Contains("/StructParents", CosText.Latin1(pdf), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_OnlyStampsTheSelectedPages()
    {
        var result = Pdf.Stamp(Pages("One", "Two", "Three"), Mark, new StampOptions { Pages = [3, 1, 1] });

        var document = Open(Succeeded(result));
        Assert.Equal([true, false, true], document.Pages.Select(static p => p.Resources.ContainsKey("XObject")));
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_LeavesAPageAloneIfTheFactoryGivesNothing()
    {
        var result = Pdf.Stamp(Pages("One", "Two"), static (page, _) => page == 2 ? Mark : null);

        var document = Open(Succeeded(result));
        Assert.Equal([false, true], document.Pages.Select(static p => p.Resources.ContainsKey("XObject")));
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_ReportsSelectedPagesOutsideTheDocument()
    {
        var result = Pdf.Stamp(Pages("One"), Mark, new StampOptions { Pages = [1, 2] });

        Assert.False(result.Succeeded);
        Assert.True(result.Pdf.IsEmpty);
        Assert.Equal("SPDF-OPS-003 /options/pages/1", result.Diagnostics.Select(static d => $"{d.Code} {d.Path}").Single());
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_KeepsUriLinksOfTheOverlayClickable()
    {
        var overlay = new Positioned(new Paragraph([new Link("Terms") { Uri = "https://example.com/terms" }]))
        {
            Anchor = Anchor.TopLeft,
            X = 20,
            Y = 30,
            Width = 100,
        };

        var document = Open(Succeeded(Pdf.Stamp(HandWrittenPdfs.Page("", "/MediaBox [0 0 200 300] /Rotate 90"), overlay)));

        var link = Assert.Single(Annotations(document, 0));
        Assert.Equal("https://example.com/terms", DecodeText(Assert.IsType<CosString>(Dictionary(document, link, "A")["URI"])));

        // Shown 30 pt below the top and 20 pt from the left of the turned page: along the left edge of the unturned one.
        var rectangle = Array(document, link, "Rect").Select(static v => v is CosReal real ? real.Value : ((CosInteger)v).Value).ToArray();
        Assert.Equal(30, rectangle[0], 1);
        Assert.Equal(20, rectangle[1], 1);
        Assert.InRange(rectangle[2], 40, 50);
        Assert.InRange(rectangle[3], 40, 60);
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_DrawsSvgImagesFromTheStampResources()
    {
        var logo = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 4 4'><rect width='4' height='4' fill='#123456'/></svg>"u8;
        var overlay = new Image("logo") { Alt = "Logo", Width = 40 };
        var options = new StampOptions { Resources = [new("logo", ResourceSource.Inline(logo.ToArray()))] };

        var pdf = Succeeded(Pdf.Stamp(Pages("One"), overlay, options));
        var missing = Pdf.Stamp(Pages("One"), overlay);

        var document = Open(pdf);
        var form = Dictionary(document, Dictionary(document, document.Pages[0].Resources, "XObject"), "SpStamp1");
        Assert.NotEmpty(Dictionary(document, Dictionary(document, form, "Resources"), "XObject"));
        Assert.False(missing.Succeeded);
        Assert.All(missing.Diagnostics, static d => Assert.StartsWith("/overlay", d.Path, StringComparison.Ordinal));
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_ReportsFieldsItCannotStamp()
    {
        var result = Pdf.Stamp(Pages("One"), new TextField("late") { Label = "Late" });

        Assert.False(result.Succeeded);
        var error = Assert.Single(result.Diagnostics);
        Assert.Equal(("SPDF-FRM-005", DiagnosticSeverity.Error, "/overlay"), (error.Code, error.Severity, error.Path));
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_WarnsThatSignaturesBecomeInvalid()
    {
        var signed = PdfSigner.Sign(Render(new Paragraph("Signed")).Revision!, TestCertificates.Rsa, new SignatureOptions
        {
            SigningTime = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero),
        });

        var result = Pdf.Stamp(signed.Bytes, Mark);

        Succeeded(result);
        Assert.Equal("SPDF-OPS-007", Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_EncryptsTheResultWhenAsked()
    {
        var encryption = new PdfEncryption { Seed = Enumerable.Repeat((byte)7, 32).ToArray(), UserPassword = "user" };

        var pdf = Succeeded(Pdf.Stamp(Pages("One"), Mark, renderOptions: new RenderOptions { Encryption = encryption }));

        Assert.StartsWith("%PDF-2.0\n", CosText.Latin1(pdf), StringComparison.Ordinal);
        Assert.Contains("Encrypted", TestPdf.OpenError(pdf.ToArray()), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_ReportsUnreadableInput()
    {
        var result = Pdf.Stamp(CosText.Bytes("%PDF-1.7\n"), Mark);

        Assert.Equal("SPDF-OPS-001 /pdf", result.Diagnostics.Select(static d => $"{d.Code} {d.Path}").Single());
        Assert.True(result.Pdf.IsEmpty);
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_DoesNotThrowOnDamagedInput()
    {
        var source = HandWrittenPdfs.InheritedAttributes();
        for (var at = 0; at < source.Length; at += 5)
        {
            var damaged = source.ToArray();
            damaged[at] = (byte)((at % 2) == 0 ? '9' : ' ');

            var result = Pdf.Stamp(damaged, Mark);

            Assert.Equal(result.Succeeded, result.Diagnostics.All(static d => d.Severity != DiagnosticSeverity.Error));
        }
    }

    [Fact]
    [Spec("DOC-004/R3")]
    public void Stamp_IsDeterministic()
    {
        var source = Pages("One", "Two");

        Assert.Equal(Pdf.Stamp(source, Mark).Pdf.ToArray(), Pdf.Stamp(source, Mark).Pdf.ToArray());
    }
}
