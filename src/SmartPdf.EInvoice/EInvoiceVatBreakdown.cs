namespace SmartPdf.EInvoice;

/// <summary>Net amount and VAT of one category and rate.</summary>
/// <param name="Category">VAT category.</param>
/// <param name="Rate">VAT rate in percent.</param>
/// <param name="BasisAmount">Lines minus allowances plus charges of this category and rate.</param>
/// <param name="TaxAmount">VAT on the basis, rounded to two decimals.</param>
public sealed record EInvoiceVatBreakdown(EInvoiceVatCategory Category, decimal Rate, decimal BasisAmount, decimal TaxAmount);
