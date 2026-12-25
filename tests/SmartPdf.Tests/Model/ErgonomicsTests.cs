using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Fonts;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Tests.Model;

public sealed class ErgonomicsTests
{
    [Fact]
    [Spec("API-003/R1")]
    public void BorderAll_IsABorderOfOneWidthAndColor()
    {
        Assert.Equal(new Border { Width = 2 }, Border.All(2));
        Assert.Equal(Color.Black, Border.All(2).Color);
        Assert.Equal(new Border { Width = Length.Mm(1), Color = Color.Parse("#1D4ED8") }, Border.All(Length.Mm(1), Color.Parse("#1D4ED8")));
    }

    [Fact]
    [Spec("API-003/R2")]
    public void EdgesOnly_SetsTheNamedSides()
    {
        Assert.Equal(new Edges(), Edges.Only());
        Assert.Equal(new Edges { Bottom = 4 }, Edges.Only(bottom: 4));
        Assert.Equal(new Edges { Top = 1, Right = 2, Bottom = 3, Left = 4 }, Edges.Only(1, 2, 3, 4));
    }

    [Fact]
    [Spec("API-003/R3")]
    public void Landscape_SwapsWidthAndHeight()
    {
        Assert.Equal(new PageSize { Width = Length.Mm(297), Height = Length.Mm(210) }, PageSize.A4.Landscape());
        Assert.Equal(PageSize.A4, PageSize.A4.Landscape().Landscape());
    }

    [Fact]
    [Spec("API-003/R4")]
    public void WithFonts_ReplacesAllDefaultFonts()
    {
        var options = DefaultFonts.CreateRenderOptions() with { MaxPages = 3 };

        var own = options.WithFonts(TestFonts.DejaVuSansMono);

        Assert.Equal((TestFonts.DejaVuSansMono, null, null, 3), (own.DefaultFont, own.DefaultBoldFont, own.DefaultItalicFont, own.MaxPages));
        var all = new RenderOptions().WithFonts(DefaultFonts.Regular, DefaultFonts.Bold, DefaultFonts.Italic);
        Assert.Equal((DefaultFonts.Regular, DefaultFonts.Bold, DefaultFonts.Italic), (all.DefaultFont, all.DefaultBoldFont, all.DefaultItalicFont));
    }
}
