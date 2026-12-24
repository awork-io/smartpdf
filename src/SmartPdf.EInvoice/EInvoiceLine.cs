namespace SmartPdf.EInvoice;

/// <summary>One invoice line.</summary>
public sealed record EInvoiceLine
{
    /// <summary>Line number or identifier, unique within the invoice.</summary>
    public required string Id { get; init; }

    /// <summary>Name of the article or service.</summary>
    public required string Name { get; init; }

    /// <summary>Longer description. Profiles below EN 16931 leave it out.</summary>
    public string? Description { get; init; }

    /// <summary>Quantity. Negative on a line that takes something back.</summary>
    public required decimal Quantity { get; init; }

    /// <summary>UN/ECE Recommendation 20 unit code: <c>C62</c> one, <c>HUR</c> hour, <c>DAY</c> day.</summary>
    public string UnitCode { get; init; } = "C62";

    /// <summary>Price of one unit without VAT. Not negative.</summary>
    public required decimal NetUnitPrice { get; init; }

    /// <summary>VAT category.</summary>
    public EInvoiceVatCategory VatCategory { get; init; }

    /// <summary>VAT rate in percent, for example <c>19</c>.</summary>
    public required decimal VatRate { get; init; }
}
