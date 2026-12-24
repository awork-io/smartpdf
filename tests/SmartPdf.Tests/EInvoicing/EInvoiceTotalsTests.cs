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
}
