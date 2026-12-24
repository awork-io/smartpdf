namespace SmartPdf.EInvoice;

/// <summary>Seller or buyer.</summary>
public sealed record EInvoiceParty
{
    /// <summary>Legal name.</summary>
    public required string Name { get; init; }

    /// <summary>Postal address.</summary>
    public required EInvoiceAddress Address { get; init; }

    /// <summary>VAT identification number with its country prefix, for example <c>DE123456789</c>.</summary>
    public string? VatId { get; init; }

    /// <summary>Address that receives electronic invoices. XRechnung requires it for both parties.</summary>
    public string? ElectronicAddress { get; init; }

    /// <summary>
    /// What kind of address <see cref="ElectronicAddress"/> is (EAS code list): <c>EM</c> for email, <c>0204</c> for a
    /// Leitweg-ID.
    /// </summary>
    public string ElectronicAddressScheme { get; init; } = "EM";

    /// <summary>Contact of the party. Profiles below EN 16931 leave it out.</summary>
    public EInvoiceContact? Contact { get; init; }
}
