using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Layout;
using Xunit;

namespace SmartPdf.Tests.Document;

public sealed class AcroFormTests
{
    private const ConformanceProfile Profiles = ConformanceProfile.PdfA2b | ConformanceProfile.PdfUA1;

    [Fact]
    [Spec("DOC-003/R1")]
    public void Fields_AreListedInTheCatalogWithTheirFonts()
    {
        var result = Render(new TextField("name") { Label = "Name" }, new CheckBox("ok") { Label = "OK" });

        var pdf = CosText.Latin1(result.Pdf);
        Assert.Matches(@"/AcroForm << /Fields \[\d+ 0 R \d+ 0 R\] /DR << /Font << /F1 \d+ 0 R >> >> >>", pdf);
        Assert.DoesNotContain("/NeedAppearances", pdf, StringComparison.Ordinal);
        Assert.Equal(2, PdfStructure.Annotations(result).Count);
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void TextField_WritesValueDefaultFlagsAndAppearance()
    {
        var result = Render(new TextField("notes")
        {
            Label = "Notes",
            Value = "Line one\r\nLine two\nLine three",
            Multiline = true,
            Required = true,
            ReadOnly = true,
            MaxLength = 80,
        });

        var widget = Widget(result, "notes");
        Assert.Contains("/FT /Tx", widget, StringComparison.Ordinal);
        var value = Hex("Line one\rLine two\rLine three");
        Assert.Contains($"/V {value}", widget, StringComparison.Ordinal);
        Assert.Contains($"/DV {value}", widget, StringComparison.Ordinal);
        Assert.Contains("/Ff 4099", widget, StringComparison.Ordinal);
        Assert.Contains("/MaxLen 80", widget, StringComparison.Ordinal);
        Assert.Matches(@"/DA \(/F1 10 Tf [\d. ]+ rg\)", widget);

        var (dictionary, content) = Appearance(result, widget);
        Assert.Contains("/Subtype /Form", dictionary, StringComparison.Ordinal);
        Assert.Contains("/Font << /F1 ", dictionary, StringComparison.Ordinal);
        Assert.Contains("/Tx BMC", content, StringComparison.Ordinal);
        Assert.Equal(3, Regex.Count(content, "BT\n"));
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void EmptyTextField_HasNoValueAndPaintsThePlaceholderGray()
    {
        var result = Render(new TextField("mail") { Label = "Mail", Placeholder = "you@example.com" });

        var widget = Widget(result, "mail");

        // Only the placeholder is gray, not the label or what a reader types.
        Assert.Contains("/DA (/F1 10 Tf 0 0 0 rg)", widget, StringComparison.Ordinal);
        Assert.Equal(Color.Rgb(0, 0, 0), result.Box(0, "/sections/0/content/0").Style!.Color);
        Assert.Contains("0.4196 0.4471 0.502 rg", Appearance(result, widget).Content, StringComparison.Ordinal);
        Assert.DoesNotContain("0.4196 0.4471 0.502 rg", Encoding.Latin1.GetString(PageContent(result)), StringComparison.Ordinal);
        Assert.DoesNotContain("/V ", widget, StringComparison.Ordinal);
        Assert.DoesNotContain("/DV ", widget, StringComparison.Ordinal);
        Assert.DoesNotContain("/Ff ", widget, StringComparison.Ordinal);
        Assert.Contains("BT\n", Appearance(result, widget).Content, StringComparison.Ordinal);

        var filled = Render(new TextField("mail") { Label = "Mail", Value = "a@b.de", Placeholder = "you@example.com" });
        Assert.NotEqual(Appearance(result, widget).Content, Appearance(filled, Widget(filled, "mail")).Content);
    }

    [Theory]
    [Spec("DOC-003/R1")]
    [InlineData(true, "/Yes")]
    [InlineData(false, "/Off")]
    public void CheckBox_HasBothStatesAndShowsTheCurrentOne(bool isChecked, string state)
    {
        var result = Render(new CheckBox("agree") { Label = "I agree", Checked = isChecked });

        var widget = Widget(result, "agree");
        Assert.Contains("/FT /Btn", widget, StringComparison.Ordinal);
        Assert.Contains($"/V {state}", widget, StringComparison.Ordinal);
        Assert.Contains($"/DV {state}", widget, StringComparison.Ordinal);
        Assert.Contains($"/AS {state}", widget, StringComparison.Ordinal);
        Assert.Matches(@"/AP << /N << /Yes \d+ 0 R /Off \d+ 0 R >> >>", widget);
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void Dropdown_WritesComboOptionsAndSelection()
    {
        var result = Render(new Dropdown("country") { Label = "Country", Options = ["Germany", "Österreich"], Selected = "Österreich" });

        var widget = Widget(result, "country");
        Assert.Contains("/FT /Ch", widget, StringComparison.Ordinal);
        Assert.Contains("/Ff 131072", widget, StringComparison.Ordinal);
        Assert.Contains($"/Opt [(Germany) {Hex("Österreich")}]", widget, StringComparison.Ordinal);
        Assert.Contains($"/V {Hex("Österreich")}", widget, StringComparison.Ordinal);
        Assert.Contains("BT\n", Appearance(result, widget).Content, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void EditableFields_EmbedTheGlyphsAReaderCanType()
    {
        var editable = Render(new TextField("a") { Label = "A" });
        var readOnly = Render(new TextField("a") { Label = "A", ReadOnly = true });

        // Without the extra glyphs the subset would only hold the label.
        Assert.True(editable.Pdf.Length > readOnly.Pdf.Length + 5_000);
    }

    [Fact]
    [Spec("DOC-003/R2")]
    public void Widgets_AreTaggedAsFormWithAnObjectReference()
    {
        var result = Render(new TextField("name") { Label = "Name", Value = "Ada" }, new CheckBox("ok") { Label = "OK" });

        Assert.Equal("P,Form(*),P,Form(*)", PdfStructure.Tree(result));
        var widgets = PdfStructure.Annotations(result);
        Assert.All(widgets, static w => Assert.Contains("/Subtype /Widget", w, StringComparison.Ordinal));
        Assert.All(widgets, static w => Assert.Contains("/F 4 ", w, StringComparison.Ordinal));
        Assert.All(widgets, static w => Assert.Contains("/StructParent ", w, StringComparison.Ordinal));
        Assert.Contains("/TU (Name)", widgets[0], StringComparison.Ordinal);
        Assert.Contains("/TU (OK)", widgets[1], StringComparison.Ordinal);
        Assert.Contains("/Tabs /S", PdfStructure.Pages(result)[0].Body, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-003/R2")]
    public void LinksAndFields_ShareTheParentTree()
    {
        var result = Render(
            new Paragraph([new Link("site") { Uri = "https://example.com" }]),
            new TextField("name") { Label = "Name" });

        Assert.Equal("P(Link(*)),P,Form(*)", PdfStructure.Tree(result));
        var keys = PdfStructure.Annotations(result)
            .Select(static a => int.Parse(Regex.Match(a, @"/StructParent (\d+)").Groups[1].Value, CultureInfo.InvariantCulture))
            .ToArray();
        Assert.Equal([1, 2], keys.Order());
        Assert.Contains("/ParentTreeNextKey 3", CosText.Latin1(result.Pdf), StringComparison.Ordinal);
    }

    [Theory]
    [Spec("DOC-003/R1")]
    [InlineData("")]
    [InlineData("a.b")]
    [InlineData("a\nb")]
    public void UnusableNames_AreReported(string name)
    {
        var result = Render(new TextField(name) { Label = "x" });

        Assert.Equal([("SPDF-FRM-001", "/sections/0/content/0/name")], result.Problems());
        Assert.Empty(result.Pdf.ToArray());
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void NamesUsedTwice_AreReported()
    {
        var result = Render(new TextField("x") { Label = "x" }, new CheckBox("x") { Label = "x" });

        Assert.Equal([("SPDF-FRM-001", "/sections/0/content/1/name")], result.Problems());
    }

    [Theory]
    [Spec("DOC-003/R1")]
    [InlineData("abcd", 3, false, "/value")]
    [InlineData(null, 0, false, "/maxLength")]
    [InlineData("a\nb", null, false, "/value")]
    public void UnusableValues_AreReported(string? value, int? maximum, bool multiline, string property)
    {
        var result = Render(new TextField("x") { Label = "x", Value = value, MaxLength = maximum, Multiline = multiline });

        Assert.Equal([("SPDF-FRM-002", "/sections/0/content/0" + property)], result.Problems());
        Assert.Empty(result.Pdf.ToArray());
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void UnusableOptions_AreReported()
    {
        (NodeList<string> Options, string? Selected, string Property)[] cases =
        [
            ([], null, "/options"),
            (["a", "a"], null, "/options/1"),
            (["a", ""], null, "/options/1"),
            (["a"], "b", "/selected"),
        ];

        foreach (var (options, selected, property) in cases)
        {
            var result = Render(new Dropdown("x") { Label = "x", Options = options, Selected = selected });

            Assert.Equal([("SPDF-FRM-003", "/sections/0/content/0" + property)], result.Problems());
        }
    }

    [Fact]
    [Spec("DOC-003/R2")]
    public void AccessibleProfiles_RequireALabel()
    {
        var result = Render(new CheckBox("x"));

        Assert.Equal([("SPDF-FRM-004", "/sections/0/content/0/label")], result.Problems());

        var unprofiled = SmartPdfRenderer.Render(LayoutDocuments.Doc(new CheckBox("x")), LayoutDocuments.Options);
        Assert.Empty(unprofiled.Diagnostics);
        Assert.DoesNotContain("/TU ", Widget(unprofiled, "x"), StringComparison.Ordinal);
    }

    [Fact]
    [Spec("DOC-003/R1")]
    public void MissingGlyphsInAValue_FailPreflightAtTheField()
    {
        var result = Render(new TextField("x") { Label = "x", Value = "中" });

        Assert.Equal([("SPDF-FNT-001", "/sections/0/content/0")], result.Problems());
    }

    private static RenderResult Render(params BlockNode[] content) =>
        SmartPdfRenderer.Render(LayoutDocuments.Doc(content) with { Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1] }, LayoutDocuments.Options);

    private static string Widget(RenderResult result, string name) =>
        Assert.Single(PdfStructure.Annotations(result), a => a.Contains($"/T ({name})", StringComparison.Ordinal));

    private static byte[] PageContent(RenderResult result)
    {
        var revision = new CosRevision(result.Pdf, 0, 0, [], []);
        return PdfObjects.Stream(revision, PdfObjects.Reference(PdfStructure.Pages(result)[0].Body, "Contents"));
    }

    // Text outside ASCII and control characters are written as UTF-16BE in hexadecimal.
    private static string Hex(string text) => $"<FEFF{Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text))}>";

    private static (string Dictionary, string Content) Appearance(RenderResult result, string widget)
    {
        var revision = new CosRevision(result.Pdf, 0, 0, [], []);
        var number = PdfObjects.Reference(widget, "AP << /N");
        return (PdfObjects.Dictionary(revision, number), Encoding.Latin1.GetString(PdfObjects.Stream(revision, number)));
    }
}
