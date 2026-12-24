namespace SmartPdf.EInvoice;

/// <summary>Whom to ask about the invoice. XRechnung requires it for the seller.</summary>
public sealed record EInvoiceContact
{
    /// <summary>Person or department.</summary>
    public required string Name { get; init; }

    /// <summary>Telephone number.</summary>
    public required string Telephone { get; init; }

    /// <summary>Email address.</summary>
    public required string Email { get; init; }
}
