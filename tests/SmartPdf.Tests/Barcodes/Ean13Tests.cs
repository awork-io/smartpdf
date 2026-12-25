using System.Globalization;
using SmartPdf.Barcodes;
using Xunit;

namespace SmartPdf.Tests.Barcodes;

public sealed class Ean13Tests
{
    [Theory]
    [Spec("BAR-001/R3")]
    [InlineData("400638133393", "4006381333931")]
    [InlineData("590123412345", "5901234123457")]
    [InlineData("978030640615", "9780306406157")]
    [InlineData("000000000000", "0000000000000")]
    public void CheckDigit_IsAdded(string digits, string expected)
    {
        var barcode = Ean13.Encode(digits);

        Assert.Equal(expected, barcode.Data);
        Assert.Equal(expected, LinearTestDecoder.Ean13(barcode));
        Assert.Equal(expected, Ean13.Encode(expected).Data);
        Assert.Equal((11, 7), (barcode.LeftQuietZone, barcode.RightQuietZone));
    }

    [Fact]
    [Spec("BAR-001/R3")]
    public void Modules_AreTheKnownPattern()
    {
        Assert.Equal(
            "101" + "0001011" + "0100111" + "0110011" + "0010011" + "0111101" + "0011101"
            + "01010" + "1100110" + "1101100" + "1000010" + "1011100" + "1001110" + "1000100" + "101",
            LinearTestDecoder.Modules(Ean13.Encode("5901234123457")));
    }

    [Fact]
    [Spec("BAR-001/R3")]
    public void EveryFirstDigit_DecodesBack()
    {
        for (var first = 0; first < 10; first++)
        {
            var digits = first.ToString(CultureInfo.InvariantCulture) + "12345678901";

            Assert.StartsWith(digits, LinearTestDecoder.Ean13(Ean13.Encode(digits)), StringComparison.Ordinal);
        }
    }

    [Theory]
    [Spec("BAR-001/R3")]
    [InlineData("")]
    [InlineData("40063813339")]
    [InlineData("40063813339311")]
    [InlineData("4006381333932")]
    [InlineData("40063813339X")]
    [InlineData("４00638133393")]
    public void WrongDigits_AreADiagnostic(string digits)
    {
        Assert.False(Ean13.TryEncode(digits, out var barcode, out var error));

        Assert.Null(barcode);
        Assert.Equal(("SPDF-BAR-004", "BAR-001/R3"), (error.Code, error.RequirementId));
        Assert.Throws<ArgumentException>(() => Ean13.Encode(digits));
    }
}
