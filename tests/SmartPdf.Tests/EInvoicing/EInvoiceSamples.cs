using SmartPdf.EInvoice;

namespace SmartPdf.Tests.EInvoicing;


/// <summary>Small invoices shared by the unit and conformance tests.</summary>
internal static class EInvoiceSamples
{
    internal static Invoice Create(EInvoiceProfile profile = EInvoiceProfile.FacturXEN16931) => new()
    {
        Profile = profile,
        InvoiceNumber = "RE-2026-7",
        IssueDate = new DateOnly(2026, 12, 1),
        DueDate = new DateOnly(2026, 12, 31),
        DeliveryDate = new DateOnly(2026, 11, 30),
        CurrencyCode = "EUR",
        BuyerReference = "04011000-12345-34",
        Seller = new EInvoiceParty
        {
            Name = "Example Seller GmbH",
            Address = new EInvoiceAddress { Street = "Main Street 1", PostalCode = "20095", City = "Hamburg", CountryCode = "DE" },
            VatId = "DE123456789",
            ElectronicAddress = "invoices@seller.example",
            Contact = new EInvoiceContact { Name = "Erika Example", Telephone = "+49 40 123456", Email = "erika@seller.example" },
        },
        Buyer = new EInvoiceParty
        {
            Name = "City of Example",
            Address = new EInvoiceAddress { Street = "Town Hall 2", PostalCode = "28195", City = "Bremen", CountryCode = "DE" },
            VatId = "DE987654321",
            ElectronicAddress = "ap@buyer.example",
        },
        PaymentMeans = new EInvoicePaymentMeans { Iban = "DE89370400440532013000", PaymentTerms = "30 days net." },
        Lines =
        [
            new EInvoiceLine { Id = "1", Name = "Consulting", Description = "On site", Quantity = 3, UnitCode = "HUR", NetUnitPrice = 120m, VatRate = 19 },
            new EInvoiceLine { Id = "2", Name = "Handbook", Quantity = 2, NetUnitPrice = 24.95m, VatRate = 7 },
        ],
    };

    // Every input is in range on its own; the VAT basis of the two together is not.
    internal static Invoice BeyondTheRange() => Create() with
    {
        Lines = [new EInvoiceLine { Id = "1", Name = "Plant", Quantity = 1, NetUnitPrice = 900_000_000_000m, VatRate = 19 }],
        Charges = [new EInvoiceAllowanceCharge { Reason = "Installation", Amount = 200_000_000_000m, VatRate = 19 }],
    };
}
