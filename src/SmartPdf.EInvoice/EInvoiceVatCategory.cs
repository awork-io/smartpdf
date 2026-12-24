namespace SmartPdf.EInvoice;

/// <summary>VAT category of a line, allowance or charge (UNCL 5305).</summary>
public enum EInvoiceVatCategory
{
    /// <summary>Standard or reduced rate (<c>S</c>). The rate is above zero.</summary>
    Standard,

    /// <summary>Zero rated (<c>Z</c>). The rate is zero.</summary>
    ZeroRated,

    /// <summary>Exempt from VAT (<c>E</c>). The rate is zero and <see cref="EInvoice.ExemptionReason"/> says why.</summary>
    Exempt,

    /// <summary>Reverse charge (<c>AE</c>): the buyer owes the VAT. The rate is zero.</summary>
    ReverseCharge,
}
