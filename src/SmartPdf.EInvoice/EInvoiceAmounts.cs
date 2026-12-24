namespace SmartPdf.EInvoice;

/// <summary>The amount rules that totals and XML share.</summary>
internal static class EInvoiceAmounts
{
    // Far above any invoice, and small enough that sums of products stay inside decimal.
    private const decimal Limit = 1_000_000_000_000m;

    internal static bool InRange(decimal value) => value is >= -Limit and <= Limit;

    internal static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    // Numbers out of range count as zero. The writer reports them.
    internal static decimal LineNet(EInvoiceLine line) =>
        InRange(line.Quantity) && InRange(line.NetUnitPrice) ? Clamp(Round(line.Quantity * line.NetUnitPrice)) : 0;

    internal static decimal SameVatLineTotal(EInvoice invoice, EInvoiceAllowanceCharge item) => invoice.Lines
        .Where(line => line.VatCategory == item.VatCategory && line.VatRate == item.VatRate)
        .Sum(LineNet);

    internal static decimal Of(EInvoice invoice, EInvoiceAllowanceCharge item)
    {
        if (item.Amount is { } amount)
        {
            return InRange(amount) ? Round(amount) : 0;
        }

        return item.Percent is { } percent && InRange(percent)
            ? Clamp(Round(SameVatLineTotal(invoice, item) / 100 * percent))
            : 0;
    }

    private static decimal Clamp(decimal amount) => InRange(amount) ? amount : 0;
}
