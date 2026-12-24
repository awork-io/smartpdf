namespace SmartPdf.Core.Model;

/// <summary>
/// The profile of the XML invoice in a Factur-X (ZUGFeRD) document.
/// </summary>
public enum FacturXConformanceLevel
{
    /// <summary><c>MINIMUM</c>: totals and parties only.</summary>
    Minimum,

    /// <summary><c>BASIC WL</c>: without invoice lines.</summary>
    BasicWL,

    /// <summary><c>BASIC</c>.</summary>
    Basic,

    /// <summary><c>EN 16931</c>: the European standard invoice.</summary>
    EN16931,

    /// <summary><c>EXTENDED</c>.</summary>
    Extended,

    /// <summary><c>XRECHNUNG</c>: the German XRechnung, attached as <c>xrechnung.xml</c>.</summary>
    XRechnung,
}
