using System.Reflection;
using System.Runtime.Loader;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Fonts;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.Fonts;

public sealed class DefaultFontsTests
{
    private const string Regular = "NotoSans-Regular";
    private const string Bold = "NotoSans-Bold";

    private static readonly PdfDocument Hello = new()
    {
        Title = "Hello",
        Language = "en",
        Sections = [new Section { Content = [new Heading(1, "Hello"), new Paragraph(["from ", new Strong("SmartPdf")])] }],
    };

    [Fact]
    [Spec("API-002/R4")]
    public void Pdf_RendersRegularAndBoldTextWithoutAnySetup()
    {
        var result = Pdf.Render(Hello);
        var fromJson = Pdf.RenderJson(SmartPdfJson.ToJson(Hello));

        Assert.Empty(result.Diagnostics);
        Assert.True(result.Pdf.Span.SequenceEqual(fromJson.Pdf.Span));
        var boxes = result.Layout.Pages[0].Boxes;
        Assert.Equal([Bold, Regular], boxes.Select(static b => b.Font!.PostScriptName));
        Assert.Equal([Regular, Bold], Fonts(Hello, DefaultFonts.CreateRenderOptions(), block: 1));
    }

    [Fact]
    [Spec("API-002/R4")]
    public void HostSettings_KeepTheDefaultFonts()
    {
        var options = new RenderOptions { ResourceResolver = DenyAllResourceResolver.Instance };

        Assert.True(Pdf.Render(Hello).Pdf.Span.SequenceEqual(Pdf.Render(Hello, options).Pdf.Span));
    }

    [Fact]
    [Spec("API-002/R4")]
    public void HostFont_IsNotMixedWithNotoBold()
    {
        var result = Pdf.Render(Hello, new RenderOptions { DefaultFont = TestFonts.DejaVuSansMono });

        Assert.Empty(result.Diagnostics);
        Assert.All(
            result.Layout.Pages[0].Boxes,
            static b => Assert.Equal(TestFonts.DejaVuSansMono.PostScriptName, b.Font!.PostScriptName));
    }

    [Fact]
    [Spec("API-002/R4")]
    public void NamedFontFamily_WinsOverTheBoldDefault()
    {
        var document = Hello with
        {
            Theme = new Theme { Text = new TextStyle { FontFamily = "mono" } },
            Resources = [new("mono", ResourceSource.Inline(TestFonts.Bytes("DejaVuSansMono.ttf")))],
        };

        var mono = TestFonts.DejaVuSansMono.PostScriptName;
        Assert.Equal([mono, mono], Fonts(document, DefaultFonts.CreateRenderOptions(), block: 1));
        Assert.Equal([mono], Fonts(document, DefaultFonts.CreateRenderOptions(), block: 0));
    }

    [Fact]
    [Spec("API-002/R5")]
    public void OnlyTheFontPackageCarriesFonts()
    {
        var core = typeof(Length).Assembly;
        var fonts = typeof(DefaultFonts).Assembly;

        Assert.DoesNotContain(core.GetManifestResourceNames(), static n => n.EndsWith("tf", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(
            ["SmartPdf.Fonts.NotoSans-Bold.ttf", "SmartPdf.Fonts.NotoSans-Italic.ttf", "SmartPdf.Fonts.NotoSans-Regular.ttf"],
            fonts.GetManifestResourceNames().Order(StringComparer.Ordinal));
        Assert.All(
            new[] { core, fonts, typeof(Pdf).Assembly },
            static a => Assert.Contains(
                a.GetCustomAttributes<AssemblyMetadataAttribute>(),
                static m => m is { Key: "IsTrimmable", Value: "True" }));
    }

    [Fact]
    [Spec("API-002/R5")]
    public void Italic_IsASlantedNotoSansWithTheMetricsAndCoverageOfRegular()
    {
        var italic = DefaultFonts.Italic;
        var regular = DefaultFonts.Regular;

        Assert.Equal("NotoSans-Italic", italic.PostScriptName);
        Assert.True(italic.ItalicAngle < 0);
        Assert.Equal(0, regular.ItalicAngle);
        Assert.Equal(
            (regular.UnitsPerEm, regular.Ascender, regular.Descender),
            (italic.UnitsPerEm, italic.Ascender, italic.Descender));

        // Latin, Greek and Cyrillic letters have glyphs with a width.
        foreach (var rune in "Agß€ΩжЯ".EnumerateRunes())
        {
            var glyph = italic.GetGlyphId(rune.Value);
            Assert.NotEqual(0, glyph);
            Assert.True(italic.GetAdvanceWidth(glyph) > 0, rune.ToString());
        }
    }

    [Fact]
    [Spec("API-002/R5")]
    public void EachFont_IsParsedOnlyWhenItIsUsed()
    {
        // A second load of the assembly has its own statics, so no other test has used these fonts.
        var context = new AssemblyLoadContext(nameof(EachFont_IsParsedOnlyWhenItIsUsed), isCollectible: true);
        try
        {
            var type = context.LoadFromAssemblyPath(typeof(DefaultFonts).Assembly.Location)
                .GetType(typeof(DefaultFonts).FullName!, throwOnError: true)!;

            var regular = type.GetProperty(nameof(DefaultFonts.Regular))!.GetValue(null);

            var fonts = type.GetFields(BindingFlags.NonPublic | BindingFlags.Static)
                .Select(static f => f.GetValue(null))
                .OfType<Lazy<TrueTypeFont>>()
                .ToArray();
            Assert.Equal(3, fonts.Length);
            Assert.Same(regular, Assert.Single(fonts, static f => f.IsValueCreated).Value);
        }
        finally
        {
            context.Unload();
        }
    }

    // The PostScript names of the fonts of one block of body text, in order of appearance.
    private static string[] Fonts(PdfDocument document, RenderOptions options, int block)
    {
        var fragments = Paginator.Layout(document, options, new DiagnosticBag());
        var text = Assert.IsType<TextFragment>(fragments.Pages[0].Body[block]);
        return [.. text.Lines.SelectMany(static l => l.Spans).Select(static s => s.Run.Font.PostScriptName)];
    }
}
