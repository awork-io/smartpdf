using SmartPdf.Core.Model;

namespace SmartPdf.EInvoice;

/// <summary>The monetary totals of an invoice, derived from its lines, allowances and charges.</summary>
public sealed record EInvoiceTotals
{
    /// <summary>Sum of the line net amounts.</summary>
    public required decimal LineNetTotal { get; init; }

    /// <summary>Sum of the document-level allowances.</summary>
    public required decimal AllowanceTotal { get; init; }

    /// <summary>Sum of the document-level charges.</summary>
    public required decimal ChargeTotal { get; init; }

    /// <summary>Total without VAT.</summary>
    public required decimal TaxBasisTotal { get; init; }

    /// <summary>Basis and VAT per category and rate, in the order the invoice first uses them.</summary>
    public required NodeList<EInvoiceVatBreakdown> VatBreakdown { get; init; }

    /// <summary>Sum of the VAT amounts.</summary>
    public required decimal TaxTotal { get; init; }

    /// <summary>Total with VAT.</summary>
    public required decimal GrandTotal { get; init; }

    /// <summary>Amount to pay. Prepayments are not supported, so it is the grand total.</summary>
    public decimal DuePayable => GrandTotal;

    /// <summary>
    /// Calculates the totals. Every amount is rounded to two decimals, halves away from zero. Inputs beyond any real
    /// invoice (quantities, prices, amounts and line amounts over one trillion; rates and percents over 100) count as
    /// zero. Sums of valid inputs are kept, however large. <see cref="CiiXmlWriter.Write"/> reports both.
    /// </summary>
    /// <param name="invoice">The invoice.</param>
    /// <returns>The totals.</returns>
    public static EInvoiceTotals Calculate(Invoice invoice)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        var basis = new List<(EInvoiceVatCategory Category, decimal Rate, decimal Amount)>();

        void Add(EInvoiceVatCategory category, decimal rate, decimal amount)
        {
            var index = basis.FindIndex(entry => entry.Category == category && entry.Rate == rate);
            if (index < 0)
            {
                basis.Add((category, rate, amount));
            }
            else
            {
                basis[index] = (category, rate, basis[index].Amount + amount);
            }
        }

        decimal lines = 0, allowances = 0, charges = 0;
        foreach (var line in invoice.Lines)
        {
            var net = EInvoiceAmounts.LineNet(line);
            lines += net;
            Add(line.VatCategory, line.VatRate, net);
        }

        foreach (var allowance in invoice.Allowances)
        {
            var amount = EInvoiceAmounts.Of(invoice, allowance);
            allowances += amount;
            Add(allowance.VatCategory, allowance.VatRate, -amount);
        }

        foreach (var charge in invoice.Charges)
        {
            var amount = EInvoiceAmounts.Of(invoice, charge);
            charges += amount;
            Add(charge.VatCategory, charge.VatRate, amount);
        }

        NodeList<EInvoiceVatBreakdown> breakdown =
        [
            .. basis.Select(static entry => new EInvoiceVatBreakdown(
                entry.Category,
                entry.Rate,
                entry.Amount,
                EInvoiceAmounts.InPercentRange(entry.Rate)
                    ? EInvoiceAmounts.Round(entry.Amount / 100 * entry.Rate)
                    : 0)),
        ];
        var taxBasis = lines - allowances + charges;
        var tax = breakdown.Sum(static entry => entry.TaxAmount);
        return new EInvoiceTotals
        {
            LineNetTotal = lines,
            AllowanceTotal = allowances,
            ChargeTotal = charges,
            TaxBasisTotal = taxBasis,
            VatBreakdown = breakdown,
            TaxTotal = tax,
            GrandTotal = taxBasis + tax,
        };
    }
}
