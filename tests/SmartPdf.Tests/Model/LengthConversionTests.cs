using SmartPdf.Core.Model;
using Xunit;

namespace SmartPdf.Tests.Model;

public sealed class LengthConversionTests
{
    [Fact]
    [Spec("API-002/R2")]
    public void Numbers_ConvertToPoints()
    {
        Length size = 9.5;
        var style = new TextStyle { FontSize = 16, LetterSpacing = 0.5 };

        Assert.Equal(Length.Pt(9.5), size);
        Assert.Equal((Length.Pt(16), Length.Pt(0.5)), (style.FontSize, style.LetterSpacing));
        Assert.Equal(new Spacer(Length.Pt(18)), new Spacer(18));
        Assert.Equal(new BoxStyle { CornerRadius = Length.Pt(10) }, new BoxStyle { CornerRadius = 10 });
    }
}
