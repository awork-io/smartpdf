namespace SmartPdf.EInvoice;

/// <summary>Postal address of a party.</summary>
public sealed record EInvoiceAddress
{
    /// <summary>Street and house number.</summary>
    public string? Street { get; init; }

    /// <summary>City. XRechnung requires it.</summary>
    public string? City { get; init; }

    /// <summary>Post code. XRechnung requires it.</summary>
    public string? PostalCode { get; init; }

    /// <summary>ISO 3166-1 two-letter country code, for example <c>DE</c>.</summary>
    public required string CountryCode { get; init; }
}
