namespace SmartPdf.EInvoice;

/// <summary>Which specification the XML follows and how much of the invoice it carries.</summary>
public enum EInvoiceProfile
{
    /// <summary>Factur-X MINIMUM: parties and totals only. Not an invoice under German law.</summary>
    FacturXMinimum,

    /// <summary>Factur-X BASIC WL: document data without lines. Not an invoice under German law.</summary>
    FacturXBasicWL,

    /// <summary>Factur-X BASIC: a subset of EN 16931 with lines.</summary>
    FacturXBasic,

    /// <summary>Factur-X / ZUGFeRD EN 16931: the European standard invoice.</summary>
    FacturXEN16931,

    /// <summary>XRechnung 3.0: the German public sector's rules on top of EN 16931.</summary>
    XRechnung30,
}
