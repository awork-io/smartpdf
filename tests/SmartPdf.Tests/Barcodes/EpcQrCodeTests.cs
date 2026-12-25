using System.Globalization;
using SmartPdf.Barcodes;
using Xunit;

namespace SmartPdf.Tests.Barcodes;

public sealed class EpcQrCodeTests
{
    private static readonly EpcPayment Payment = new()
    {
        BeneficiaryName = "Franz Mustermänn",
        Iban = "DE71 1102 2033 0123 4567 89",
        Bic = "BHBLDEHHXXX",
        Amount = 12.3m,
        Purpose = "GDDS",
        Reference = "RF18539007547034",
    };

    [Fact]
    [Spec("BAR-001/R2")]
    public void Payload_FollowsEpc069()
    {
        Assert.Equal(
            "BCD\n002\n1\nSCT\nBHBLDEHHXXX\nFranz Mustermänn\nDE71110220330123456789\nEUR12.3\nGDDS\nRF18539007547034",
            EpcQrCode.CreatePayload(Payment));
    }

    [Fact]
    [Spec("BAR-001/R2")]
    public void EmptyFields_AreKeptUpToTheLastOneThatIsSet()
    {
        var minimal = new EpcPayment { BeneficiaryName = "Muster GmbH", Iban = "de89370400440532013000" };

        Assert.Equal("BCD\n002\n1\nSCT\n\nMuster GmbH\nDE89370400440532013000", EpcQrCode.CreatePayload(minimal));
        Assert.Equal(
            "BCD\n002\n1\nSCT\n\nMuster GmbH\nDE89370400440532013000\n\n\n\nInvoice 7\nThank you",
            EpcQrCode.CreatePayload(minimal with { Text = "Invoice 7", Information = "Thank you" }));
    }

    [Theory]
    [Spec("BAR-001/R2")]
    [InlineData("0.01", "EUR0.01")]
    [InlineData("119", "EUR119")]
    [InlineData("119.00", "EUR119")]
    [InlineData("1234.50", "EUR1234.5")]
    [InlineData("999999999.99", "EUR999999999.99")]
    public void Amount_IsWrittenWithADot(string amount, string expected)
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            var payload = EpcQrCode.CreatePayload(Payment with { Amount = decimal.Parse(amount, CultureInfo.InvariantCulture) });

            Assert.Equal(expected, payload.Split('\n')[7]);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    [Spec("BAR-001/R2")]
    public void Symbol_HasLevelMAndDecodesToThePayload()
    {
        var matrix = EpcQrCode.Encode(Payment);

        Assert.Equal(QrErrorCorrection.M, matrix.ErrorCorrection);
        Assert.Equal(EpcQrCode.CreatePayload(Payment), QrTestDecoder.Decode(matrix));
    }

    public static TheoryData<EpcPayment, string> InvalidPayments => new()
    {
        { Payment with { BeneficiaryName = " " }, "/beneficiaryName" },
        { Payment with { BeneficiaryName = new string('n', 71) }, "/beneficiaryName" },
        { Payment with { BeneficiaryName = "Two\nlines" }, "/beneficiaryName" },
        { Payment with { Iban = "DE71110220330123456788" }, "/iban" },
        { Payment with { Iban = "DE71-1102" }, "/iban" },
        { Payment with { Iban = string.Empty }, "/iban" },
        { Payment with { Bic = "BHBLDE" }, "/bic" },
        { Payment with { Bic = "BHBL12HHXXX" }, "/bic" },
        { Payment with { Amount = 0 }, "/amount" },
        { Payment with { Amount = -1 }, "/amount" },
        { Payment with { Amount = 1_000_000_000 }, "/amount" },
        { Payment with { Amount = 1.005m }, "/amount" },
        { Payment with { Purpose = "GOODS" }, "/purpose" },
        { Payment with { Purpose = "A B" }, "/purpose" },
        { Payment with { Reference = new string('1', 36) }, "/reference" },
        { Payment with { Reference = null, Text = new string('t', 141) }, "/text" },
        { Payment with { Information = new string('i', 71) }, "/information" },
        { Payment with { Text = "and a reference" }, "/text" },
        { Payment with { Reference = null, BeneficiaryName = new string('€', 70), Text = new string('€', 140) }, string.Empty },
    };

    [Theory]
    [Spec("BAR-001/R2")]
    [MemberData(nameof(InvalidPayments))]
    public void InvalidFields_AreDiagnostics(EpcPayment payment, string path)
    {
        Assert.False(EpcQrCode.TryCreatePayload(payment, out var payload, out var errors));
        Assert.False(EpcQrCode.TryEncode(payment, out var matrix, out var encodeErrors));

        Assert.Null(payload);
        Assert.Null(matrix);
        var error = Assert.Single(errors);
        Assert.Equal(("SPDF-BAR-002", path, "BAR-001/R2"), (error.Code, error.Path, error.RequirementId));
        Assert.Equal(errors, encodeErrors);
        Assert.Contains(error.Message, Assert.Throws<ArgumentException>(() => EpcQrCode.Encode(payment)).Message, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("BAR-001/R2")]
    public void EveryProblem_IsReportedAtOnce()
    {
        var payment = new EpcPayment { BeneficiaryName = string.Empty, Iban = "XX", Amount = 0 };

        Assert.False(EpcQrCode.TryCreatePayload(payment, out _, out var errors));

        Assert.Equal(["/beneficiaryName", "/iban", "/amount"], errors.Select(static e => e.Path));
    }

    [Fact]
    [Spec("BAR-001/R2")]
    public void LargestPayload_FitsVersion13()
    {
        // 331 bytes: the limit of EPC069-12.
        var payment = Payment with { Reference = null, BeneficiaryName = new string('n', 70), Text = new string('é', 60) };
        var payload = EpcQrCode.CreatePayload(payment);
        var padding = 331 - System.Text.Encoding.UTF8.GetByteCount(payload);
        var largest = payment with { Text = payment.Text + new string('t', padding) };

        var matrix = EpcQrCode.Encode(largest);

        Assert.Equal(13, matrix.Version);
        Assert.False(EpcQrCode.TryEncode(largest with { Text = largest.Text + "t" }, out _, out _));
    }
}
