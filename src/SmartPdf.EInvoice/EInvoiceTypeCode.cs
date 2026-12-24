namespace SmartPdf.EInvoice;

/// <summary>Kind of document. The values are the UNTDID 1001 codes.</summary>
public enum EInvoiceTypeCode
{
    /// <summary>Commercial invoice (380).</summary>
    CommercialInvoice = 380,

    /// <summary>Credit note (381). Its quantities and amounts are positive.</summary>
    CreditNote = 381,
}
