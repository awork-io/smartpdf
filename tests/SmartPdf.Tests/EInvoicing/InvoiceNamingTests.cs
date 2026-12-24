// Deliberately outside the SmartPdf namespaces: this is how a caller's code sees the types.
using SmartPdf.EInvoice;
using Xunit;

namespace InvoiceConsumer;

public sealed class InvoiceNamingTests
{
    [Fact]
    [SmartPdf.Tests.Spec("EINV-001/R1")]
    public void Invoice_DoesNotShareItsNameWithItsNamespace()
    {
        var invoice = new Invoice
        {
            Profile = EInvoiceProfile.FacturXMinimum,
            InvoiceNumber = "1",
            IssueDate = new DateOnly(2026, 12, 1),
            CurrencyCode = "EUR",
            Seller = new EInvoiceParty { Name = "Seller", Address = new EInvoiceAddress { CountryCode = "DE" } },
            Buyer = new EInvoiceParty { Name = "Buyer", Address = new EInvoiceAddress { CountryCode = "DE" } },
        };

        Assert.Equal("SmartPdf.EInvoice.Invoice", invoice.GetType().FullName);
    }
}
