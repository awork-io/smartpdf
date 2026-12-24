using SmartPdf.Core.Content;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Cos;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Content;

public sealed class MarkedContentTests
{
    [Fact]
    [Spec("CNF-001/R4")]
    public void TaggedContentAndArtifacts_AreBracketed()
    {
        var builder = new ContentStreamBuilder();

        builder.BeginMarkedContent("P", 3);
        builder.FillRectangle(10, 20.5, 30, 40);
        builder.EndMarkedContent();
        builder.BeginArtifact();
        builder.FillRectangle(0, 0, 1, 1);
        builder.EndMarkedContent();

        Assert.Equal(
            "/P << /MCID 3 >> BDC\n10 20.5 30 40 re\nf\nEMC\n/Artifact BMC\n0 0 1 1 re\nf\nEMC\n",
            CosText.Latin1(builder.ToStream().Data));
        Assert.False(builder.HasUnmarkedContent);
    }

    [Fact]
    [Spec("CNF-001/R4")]
    public void PaintingOutsideASection_IsTracked()
    {
        var builder = new ContentStreamBuilder();
        builder.BeginArtifact();
        builder.FillRectangle(0, 0, 1, 1);
        builder.EndMarkedContent();

        // An /ActualText span is marked content, but neither a tag nor an artifact.
        builder.ShowGlyphRun(new BasicTextShaper().Shape("/\u2215", TestFonts.NotoSans), new EmbeddedFont(TestFonts.NotoSans), "F1", 12, 0, 0);

        Assert.True(builder.HasUnmarkedContent);
        Assert.Equal([true, false], builder.Painted.Select(static p => p.IsMarked));
        Assert.Equal("/\u2215", builder.Painted[1].Run!.Text);
    }

    [Fact]
    [Spec("CNF-001/R4")]
    public void EmptyRuns_PaintNothing()
    {
        var builder = new ContentStreamBuilder();

        builder.ShowGlyphRun(new BasicTextShaper().Shape(string.Empty, TestFonts.NotoSans), new EmbeddedFont(TestFonts.NotoSans), "F1", 12, 0, 0);

        Assert.Empty(builder.Painted);
    }

    [Fact]
    [Spec("CNF-001/R4")]
    public void Sections_CannotNestOrStayOpen()
    {
        var builder = new ContentStreamBuilder();
        Assert.Throws<InvalidOperationException>(builder.EndMarkedContent);

        builder.BeginArtifact();

        Assert.Throws<InvalidOperationException>(() => builder.BeginMarkedContent("P", 0));
        Assert.Throws<InvalidOperationException>(builder.BeginArtifact);
        Assert.Throws<InvalidOperationException>(() => builder.ToStream());
    }
}
