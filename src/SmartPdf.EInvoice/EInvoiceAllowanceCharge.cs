namespace SmartPdf.EInvoice;

/// <summary>
/// A document-level allowance (discount) or charge (surcharge). Set exactly one of <see cref="Amount"/> and
/// <see cref="Percent"/>.
/// </summary>
public sealed record EInvoiceAllowanceCharge
{
    /// <summary>What it is for, for example <c>Partner discount 3 %</c>.</summary>
    public required string Reason { get; init; }

    /// <summary>Fixed amount without VAT.</summary>
    public decimal? Amount { get; init; }

    /// <summary>Percent of the line total that has the same VAT category and rate.</summary>
    public decimal? Percent { get; init; }

    /// <summary>VAT category it belongs to.</summary>
    public EInvoiceVatCategory VatCategory { get; init; }

    /// <summary>VAT rate it belongs to.</summary>
    public required decimal VatRate { get; init; }
}
