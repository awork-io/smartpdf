using SmartPdf.Barcodes;
using Xunit;

namespace SmartPdf.Tests.Barcodes;

public sealed class Code128Tests
{
    [Fact]
    [Spec("BAR-001/R3")]
    public void Symbols_HaveTheKnownValuesAndCheckSymbol()
    {
        var barcode = Code128.Encode("Wikipedia");

        // Start B, the characters less 32, then the check symbol 88 that the decoder verifies.
        Assert.Equal(
            [104, 55, 73, 75, 73, 80, 69, 68, 73, 65],
            LinearTestDecoder.Code128Symbols(LinearTestDecoder.Modules(barcode)));
        Assert.Equal("Wikipedia", barcode.Data);
        Assert.Equal((11 * 11) + 13, barcode.ModuleCount);
        Assert.Equal((10, 10), (barcode.LeftQuietZone, barcode.RightQuietZone));
    }

    [Fact]
    [Spec("BAR-001/R3")]
    public void EveryPrintableAsciiCharacter_DecodesBack()
    {
        var text = new string([.. Enumerable.Range(32, 95).Select(static c => (char)c)]);

        Assert.Equal(text, LinearTestDecoder.Code128(Code128.Encode(text)));
    }

    // The symbols before the check symbol, the start symbol included.
    [Theory]
    [Spec("BAR-001/R3")]
    [InlineData("1", 2)]
    [InlineData("12", 2)]
    [InlineData("123", 4)]
    [InlineData("1234", 3)]
    [InlineData("12345", 5)]
    [InlineData("00340123450000000018", 11)]
    [InlineData("AB123456", 7)]
    [InlineData("AB1234567", 8)]
    [InlineData("123456AB", 7)]
    [InlineData("A1234B", 7)]
    [InlineData("A123456B", 8)]
    [InlineData("INV-2026-000123", 14)]
    public void DigitPairs_UseCodeSetCWhenThatIsShorter(string text, int symbols)
    {
        var barcode = Code128.Encode(text);

        Assert.Equal(text, LinearTestDecoder.Code128(barcode));
        Assert.Equal(symbols, LinearTestDecoder.Code128Symbols(LinearTestDecoder.Modules(barcode)).Count);
    }

    [Fact]
    [Spec("BAR-001/R3")]
    public void MixedData_DecodesBack()
    {
        var random = new Random(128);
        const string Alphabet = "0123456789012345678901234567890123456789AZaz -/~";
        for (var i = 0; i < 500; i++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(1, 30)).Select(_ => Alphabet[random.Next(Alphabet.Length)]));

            Assert.Equal(text, LinearTestDecoder.Code128(Code128.Encode(text)));
        }
    }

    [Theory]
    [Spec("BAR-001/R3")]
    [InlineData("")]
    [InlineData("Müller")]
    [InlineData("tab\there")]
    [InlineData("\u007f")]
    public void DataOutsidePrintableAscii_IsADiagnostic(string data)
    {
        Assert.False(Code128.TryEncode(data, out var barcode, out var error));

        Assert.Null(barcode);
        Assert.Equal(("SPDF-BAR-003", "BAR-001/R3"), (error.Code, error.RequirementId));
        Assert.Throws<ArgumentException>(() => Code128.Encode(data));
    }

    [Fact]
    [Spec("BAR-001/R3")]
    public void DataThatIsTooLongToScan_IsADiagnostic()
    {
        Assert.True(Code128.TryEncode(new string('x', 128), out _, out _));
        Assert.False(Code128.TryEncode(new string('x', 129), out _, out var error));
        Assert.Equal("SPDF-BAR-003", error.Code);
    }
}
