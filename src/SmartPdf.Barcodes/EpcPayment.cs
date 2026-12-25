namespace SmartPdf.Barcodes;

/// <summary>A SEPA credit transfer in euros, as a payment QR code carries it (EPC069-12).</summary>
public sealed record EpcPayment
{
    /// <summary>The name of who is paid, up to 70 characters.</summary>
    public required string BeneficiaryName { get; init; }

    /// <summary>The account of who is paid. Spaces are ignored.</summary>
    public required string Iban { get; init; }

    /// <summary>The amount in euros, 0.01 to 999,999,999.99; the payer enters it when not set.</summary>
    public decimal? Amount { get; init; }

    /// <summary>The bank of who is paid. Payments inside the EEA do not need it.</summary>
    public string? Bic { get; init; }

    /// <summary>The purpose code, up to 4 letters or digits, such as <c>GDDS</c>.</summary>
    public string? Purpose { get; init; }

    /// <summary>A structured creditor reference (ISO 11649), up to 35 characters. Not together with <see cref="Text"/>.</summary>
    public string? Reference { get; init; }

    /// <summary>Unstructured remittance information, up to 140 characters. Not together with <see cref="Reference"/>.</summary>
    public string? Text { get; init; }

    /// <summary>A note to the payer that is not sent with the payment, up to 70 characters.</summary>
    public string? Information { get; init; }
}
