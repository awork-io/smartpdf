namespace SmartPdf.EInvoice;

/// <summary>The amount rules that totals and XML share.</summary>
internal static class EInvoiceAmounts
{
    // Far above any invoice, and small enough that sums of products stay inside decimal.
    private const decimal Limit = 1_000_000_000_000m;

    internal static bool InRange(decimal value) => value is >= -Limit and <= Limit;

    // The bound of a VAT rate or percent. It keeps a computed share at or below the amount it is taken from.
    internal static bool InPercentRange(decimal value) => value is >= -100 and <= 100;

    internal static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    // Input numbers out of range count as zero; the writer reports them. A computed sum or share is never
    // replaced by zero, so that the writer can see it leave the range.
    internal static decimal LineNet(EInvoiceLine line) =>
        InRange(line.Quantity) && InRange(line.NetUnitPrice) ? Clamp(Round(line.Quantity * line.NetUnitPrice)) : 0;

    internal static decimal SameVatLineTotal(Invoice invoice, EInvoiceAllowanceCharge item) => invoice.Lines
        .Where(line => line.VatCategory == item.VatCategory && line.VatRate == item.VatRate)
        .Sum(LineNet);

    internal static decimal Of(Invoice invoice, EInvoiceAllowanceCharge item)
    {
        if (item.Amount is { } amount)
        {
            return InRange(amount) ? Round(amount) : 0;
        }

        return item.Percent is { } percent && InPercentRange(percent)
            ? Round(SameVatLineTotal(invoice, item) / 100 * percent)
            : 0;
    }

    private static decimal Clamp(decimal amount) => InRange(amount) ? amount : 0;
}
