using SmartPdf.EInvoice;
using SmartPdf.Tests.Showcase;
using Xunit;

namespace SmartPdf.Tests.EInvoicing;

public sealed class EInvoiceTotalsTests
{
    [Fact]
    [Spec("EINV-001/R1")]
    public void Showcase_HasTheTotalsItsPagesShow()
    {
        var totals = EInvoiceTotals.Calculate(InvoiceShowcase.CreateEInvoice());

        Assert.Equal(62_010.00m, totals.LineNetTotal);
        Assert.Equal(1_860.30m, totals.AllowanceTotal);
        Assert.Equal(0m, totals.ChargeTotal);
        Assert.Equal(60_149.70m, totals.TaxBasisTotal);
        Assert.Equal(11_428.44m, totals.TaxTotal);
        Assert.Equal(71_578.14m, totals.GrandTotal);
        Assert.Equal(71_578.14m, totals.DuePayable);
        Assert.Equal(
            [new EInvoiceVatBreakdown(EInvoiceVatCategory.Standard, 19, 60_149.70m, 11_428.44m)],
            totals.VatBreakdown);
    }

    [Fact]
    [Spec("EINV-001/R1")]
    public void AllowancesAndCharges_ApplyToTheirVatRate()
    {
        var invoice = EInvoiceSamples.Create() with
        {
            Allowances = [new EInvoiceAllowanceCharge { Reason = "Discount", Percent = 10, VatRate = 19 }],
            Charges = [new EInvoiceAllowanceCharge { Reason = "Shipping", Amount = 4.90m, VatRate = 7 }],
        };

        var totals = EInvoiceTotals.Calculate(invoice);

        Assert.Equal(409.90m, totals.LineNetTotal);
        Assert.Equal(36.00m, totals.AllowanceTotal);
        Assert.Equal(4.90m, totals.ChargeTotal);
        Assert.Equal(378.80m, totals.TaxBasisTotal);
        Assert.Equal(
            [
                new EInvoiceVatBreakdown(EInvoiceVatCategory.Standard, 19, 324.00m, 61.56m),
                new EInvoiceVatBreakdown(EInvoiceVatCategory.Standard, 7, 54.80m, 3.84m),
            ],
            totals.VatBreakdown);
        Assert.Equal(65.40m, totals.TaxTotal);
        Assert.Equal(444.20m, totals.GrandTotal);
    }

    [Theory]
    [Spec("EINV-001/R1")]
    [InlineData("1", "0.005", "0.01")]
    [InlineData("1", "0.015", "0.02")]
    [InlineData("-1", "0.025", "-0.03")]
    [InlineData("2.5", "0.01", "0.03")]
    public void Amounts_RoundHalvesAwayFromZero(string quantity, string price, string expected)
    {
        var invoice = EInvoiceSamples.Create() with
        {
            Lines =
            [
                new EInvoiceLine
                {
                    Id = "1",
                    Name = "Item",
                    Quantity = decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture),
                    NetUnitPrice = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture),
                    VatRate = 19,
                },
            ],
        };

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), EInvoiceTotals.Calculate(invoice).LineNetTotal);
    }

    [Fact]
    [Spec("EINV-001/R1")]
    public void Invoices_HaveValueEquality()
    {
        Assert.Equal(EInvoiceSamples.Create(), EInvoiceSamples.Create());
        Assert.Equal(EInvoiceSamples.Create().GetHashCode(), EInvoiceSamples.Create().GetHashCode());
        Assert.NotEqual(EInvoiceSamples.Create(), EInvoiceSamples.Create() with { InvoiceNumber = "other" });
        Assert.Equal(EInvoiceTotals.Calculate(EInvoiceSamples.Create()), EInvoiceTotals.Calculate(EInvoiceSamples.Create()));
    }

    [Fact]
    [Spec("EINV-001/R1")]
    public void AbsurdNumbers_DoNotOverflow()
    {
        var invoice = EInvoiceSamples.Create() with
        {
            Lines = [new EInvoiceLine { Id = "1", Name = "Item", Quantity = decimal.MaxValue, NetUnitPrice = decimal.MaxValue, VatRate = 19 }],
        };

        Assert.Equal(0m, EInvoiceTotals.Calculate(invoice).GrandTotal);
    }

    [Fact]
    [Spec("EINV-001/R1")]
    public void VatOfAVeryLargeBasis_IsNeverSilentlyZero()
    {
        var totals = EInvoiceTotals.Calculate(EInvoiceSamples.BeyondTheRange());

        var breakdown = Assert.Single(totals.VatBreakdown);
        Assert.Equal(1_100_000_000_000m, breakdown.BasisAmount);
        Assert.Equal(209_000_000_000m, breakdown.TaxAmount);
        Assert.Equal(1_309_000_000_000m, totals.GrandTotal);
    }

    [Theory]
    [Spec("EINV-001/R1")]
    [InlineData("1000000000000")]
    [InlineData("79228162514264337593543950335")]
    public void AbsurdRatesAndPercents_DoNotOverflow(string value)
    {
        var absurd = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var line = new EInvoiceLine { Id = "1", Name = "Item", Quantity = 1, NetUnitPrice = 1_000_000_000_000m, VatRate = absurd };
        var invoice = EInvoiceSamples.Create() with
        {
            Lines = [.. Enumerable.Repeat(line, 8_000)],
            Charges = [new EInvoiceAllowanceCharge { Reason = "Surcharge", Percent = absurd, VatRate = absurd }],
        };

        var result = CiiXmlWriter.Write(invoice);

        Assert.False(result.Succeeded);
        Assert.True(result.Xml.IsEmpty);
    }
}
