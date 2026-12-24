using System.Reflection;
using System.Runtime.CompilerServices;
using SmartPdf.Core.Model;
using Xunit;

namespace SmartPdf.Tests.Model;

public sealed class ImmutabilityTests
{
    [Fact]
    [Spec("API-001/R1")]
    public void PublicModelProperties_HaveNoMutableSetter()
    {
        var mutable =
            from type in typeof(PdfDocument).Assembly.GetExportedTypes()
            where type.Namespace == typeof(PdfDocument).Namespace
            from property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            let setter = property.SetMethod
            where setter is { IsPublic: true }
                && !setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit))
            select $"{type.Name}.{property.Name}";

        Assert.Empty(mutable);
    }

    [Fact]
    [Spec("API-001/R1")]
    public void Records_CompareStructurallyIncludingCollections()
    {
        static Box Create() => new([new Paragraph("a"), new Row([new Spacer(Length.Pt(4))])])
        {
            Style = new BoxStyle { Padding = Edges.All(Length.Mm(2)), Background = Color.Parse("#112233") },
        };

        Assert.Equal(Create(), Create());
        Assert.Equal(Create().GetHashCode(), Create().GetHashCode());
        Assert.NotEqual(Create(), Create() with { KeepTogether = true });
    }

    [Fact]
    [Spec("API-001/R1")]
    public void Length_ParsesUnitStrings()
    {
        Assert.Equal(Length.Mm(20), Length.Parse("20mm"));
        Assert.Equal(Length.Cm(2), Length.Parse("2cm"));
        Assert.Equal(Length.In(1), Length.Parse("1in"));
        Assert.Equal(Length.Pt(-1.5), Length.Parse("-1.5pt"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("12")]
    [InlineData("12px")]
    [InlineData(" 12pt")]
    [InlineData("12pt\n")]
    [InlineData("1,5mm")]
    public void Length_RejectsOtherStrings(string text)
    {
        Assert.False(Length.TryParse(text, out _));
        Assert.Throws<FormatException>(() => Length.Parse(text));
    }

    [Fact]
    [Spec("API-001/R1")]
    public void Color_IsOpaqueUnlessAlphaIsGiven()
    {
        Assert.Equal(255, new Color { R = 10 }.A);
        Assert.Equal(Color.Black, default);
        Assert.Equal(Color.Rgb(17, 34, 51), Color.Parse("#112233"));
        Assert.Equal(Color.Rgba(17, 34, 51, 68), Color.Parse("#11223344"));
        Assert.Equal("#AABBCC", Color.Parse("#aabbcc").ToString());
        Assert.Equal("#AABBCC00", Color.Parse("#aabbcc00").ToString());
        Assert.False(Color.TryParse("red", out _));
        Assert.False(Color.TryParse("#12345", out _));
        Assert.False(Color.TryParse("#GG0000", out _));
    }

    [Fact]
    [Spec("API-001/R1")]
    public void PageSetup_DefaultsToA4WithMargins()
    {
        var page = new PageSetup();

        Assert.Equal(PageSize.A4, page.Size);
        Assert.Equal(Edges.All(Length.Mm(20)), page.Margin);
        Assert.Equal(PageSize.A4.Height, PageSize.A4.Landscape().Width);
        var (one, two) = (Length.Pt(1), Length.Pt(2));
        Assert.Equal(new Edges { Top = one, Bottom = one, Left = two, Right = two }, Edges.Symmetric(one, two));
    }
}
