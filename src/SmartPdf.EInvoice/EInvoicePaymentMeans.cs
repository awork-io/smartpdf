namespace SmartPdf.EInvoice;

/// <summary>How to pay: a SEPA credit transfer and the terms.</summary>
public sealed record EInvoicePaymentMeans
{
    /// <summary>Account to pay to. Spaces are removed.</summary>
    public string? Iban { get; init; }

    /// <summary>Bank of the account. Only the EN 16931 and XRechnung profiles carry it.</summary>
    public string? Bic { get; init; }

    /// <summary>Payment terms as text.</summary>
    public string? PaymentTerms { get; init; }

    /// <summary>Text the buyer quotes with the payment, such as the invoice number.</summary>
    public string? Reference { get; init; }
}
