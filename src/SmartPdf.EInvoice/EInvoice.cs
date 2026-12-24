using SmartPdf.Core.Model;

namespace SmartPdf.EInvoice;

/// <summary>
/// The data of an invoice. <see cref="CiiXmlWriter"/> writes it as XML and
/// <see cref="EInvoiceExtensions.WithEInvoice"/> puts it into a PDF.
/// </summary>
public sealed record EInvoice
{
    /// <summary>Specification and level of detail of the XML.</summary>
    public required EInvoiceProfile Profile { get; init; }

    /// <summary>Invoice number.</summary>
    public required string InvoiceNumber { get; init; }

    /// <summary>Date of issue.</summary>
    public required DateOnly IssueDate { get; init; }

    /// <summary>Date the payment is due.</summary>
    public DateOnly? DueDate { get; init; }

    /// <summary>Date of delivery or service.</summary>
    public DateOnly? DeliveryDate { get; init; }

    /// <summary>Invoice or credit note.</summary>
    public EInvoiceTypeCode TypeCode { get; init; } = EInvoiceTypeCode.CommercialInvoice;

    /// <summary>ISO 4217 currency of all amounts, for example <c>EUR</c>.</summary>
    public required string CurrencyCode { get; init; }

    /// <summary>Reference the buyer asked for. For XRechnung it is the Leitweg-ID and required.</summary>
    public string? BuyerReference { get; init; }

    /// <summary>Number of the buyer's purchase order.</summary>
    public string? PurchaseOrderReference { get; init; }

    /// <summary>Who invoices.</summary>
    public required EInvoiceParty Seller { get; init; }

    /// <summary>Who pays.</summary>
    public required EInvoiceParty Buyer { get; init; }

    /// <summary>Account, reference and terms of the payment.</summary>
    public EInvoicePaymentMeans? PaymentMeans { get; init; }

    /// <summary>Invoice lines. Every profile needs them for its totals, also those that do not write them.</summary>
    public NodeList<EInvoiceLine> Lines { get; init => field = value ?? []; } = [];

    /// <summary>Document-level discounts.</summary>
    public NodeList<EInvoiceAllowanceCharge> Allowances { get; init => field = value ?? []; } = [];

    /// <summary>Document-level surcharges.</summary>
    public NodeList<EInvoiceAllowanceCharge> Charges { get; init => field = value ?? []; } = [];

    /// <summary>Why lines of category <see cref="EInvoiceVatCategory.Exempt"/> carry no VAT.</summary>
    public string? ExemptionReason { get; init; }
}
