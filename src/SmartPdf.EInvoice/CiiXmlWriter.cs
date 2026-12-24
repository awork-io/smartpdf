using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace SmartPdf.EInvoice;

/// <summary>Writes an <see cref="EInvoice"/> as UN/CEFACT Cross Industry Invoice (D16B) XML.</summary>
public static class CiiXmlWriter
{
    private static readonly XNamespace Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Udt = "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100";

    /// <summary>
    /// Checks the business rules and writes the XML of the invoice's profile. It does not throw for invoice data:
    /// problems are returned as diagnostics, and then there is no XML.
    /// </summary>
    /// <param name="invoice">The invoice.</param>
    /// <returns>The XML and the diagnostics.</returns>
    public static CiiXmlResult Write(EInvoice invoice)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        var diagnostics = EInvoiceRules.Check(invoice);
        return diagnostics.Count > 0
            ? new CiiXmlResult { Diagnostics = [.. diagnostics] }
            : new CiiXmlResult { Xml = Serialize(Document(invoice)) };
    }

    private static byte[] Serialize(XElement root)
    {
        using var buffer = new MemoryStream();
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true,
            NewLineChars = "\n",
        };
        using (var writer = XmlWriter.Create(buffer, settings))
        {
            root.Save(writer);
        }

        return buffer.ToArray();
    }

    // The profiles are ordered by how much they carry. Element order follows the XSD of each.
    private static XElement Document(EInvoice invoice)
    {
        var totals = EInvoiceTotals.Calculate(invoice);
        return new XElement(
            Rsm + "CrossIndustryInvoice",
            new XAttribute(XNamespace.Xmlns + "rsm", Rsm.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "ram", Ram.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "udt", Udt.NamespaceName),
            new XElement(
                Rsm + "ExchangedDocumentContext",
                invoice.Profile == EInvoiceProfile.XRechnung30
                    ? Wrap("BusinessProcessSpecifiedDocumentContextParameter", "ID", "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0")
                    : null,
                Wrap("GuidelineSpecifiedDocumentContextParameter", "ID", EInvoiceIdentity.Of(invoice.Profile).Guideline)),
            new XElement(
                Rsm + "ExchangedDocument",
                Element("ID", invoice.InvoiceNumber),
                Element("TypeCode", ((int)invoice.TypeCode).ToString(CultureInfo.InvariantCulture)),
                Date("IssueDateTime", invoice.IssueDate)),
            new XElement(
                Rsm + "SupplyChainTradeTransaction",
                invoice.Profile >= EInvoiceProfile.FacturXBasic ? invoice.Lines.Select(line => Line(line, invoice.Profile)) : null,
                Agreement(invoice),
                Delivery(invoice),
                Settlement(invoice, totals)));
    }

    private static XElement Line(EInvoiceLine line, EInvoiceProfile profile) => new(
        Ram + "IncludedSupplyChainTradeLineItem",
        Wrap("AssociatedDocumentLineDocument", "LineID", line.Id),
        new XElement(
            Ram + "SpecifiedTradeProduct",
            Element("Name", line.Name),
            profile >= EInvoiceProfile.FacturXEN16931 ? Optional("Description", line.Description) : null),
        new XElement(
            Ram + "SpecifiedLineTradeAgreement",
            Wrap("NetPriceProductTradePrice", "ChargeAmount", Price(line.NetUnitPrice))),
        new XElement(
            Ram + "SpecifiedLineTradeDelivery",
            new XElement(Ram + "BilledQuantity", new XAttribute("unitCode", line.UnitCode), Number(line.Quantity))),
        new XElement(
            Ram + "SpecifiedLineTradeSettlement",
            TaxCategory("ApplicableTradeTax", line.VatCategory, line.VatRate),
            Wrap("SpecifiedTradeSettlementLineMonetarySummation", "LineTotalAmount", Amount(EInvoiceAmounts.LineNet(line)))));

    private static XElement Agreement(EInvoice invoice) => new(
        Ram + "ApplicableHeaderTradeAgreement",
        Optional("BuyerReference", invoice.BuyerReference),
        Party("SellerTradeParty", invoice.Seller, invoice.Profile, isSeller: true),
        Party("BuyerTradeParty", invoice.Buyer, invoice.Profile, isSeller: false),
        string.IsNullOrWhiteSpace(invoice.PurchaseOrderReference)
            ? null
            : Wrap("BuyerOrderReferencedDocument", "IssuerAssignedID", invoice.PurchaseOrderReference));

    private static XElement Party(string name, EInvoiceParty party, EInvoiceProfile profile, bool isSeller)
    {
        // MINIMUM knows the seller's country and VAT ID, and only the name of the buyer.
        var minimum = profile == EInvoiceProfile.FacturXMinimum;
        var address = party.Address;
        return new XElement(
            Ram + name,
            Element("Name", party.Name),
            profile >= EInvoiceProfile.FacturXEN16931 && party.Contact is { } contact
                ? new XElement(
                    Ram + "DefinedTradeContact",
                    Element("PersonName", contact.Name),
                    Wrap("TelephoneUniversalCommunication", "CompleteNumber", contact.Telephone),
                    Wrap("EmailURIUniversalCommunication", "URIID", contact.Email))
                : null,
            minimum && !isSeller
                ? null
                : new XElement(
                    Ram + "PostalTradeAddress",
                    minimum ? null : Optional("PostcodeCode", address.PostalCode),
                    minimum ? null : Optional("LineOne", address.Street),
                    minimum ? null : Optional("CityName", address.City),
                    Element("CountryID", address.CountryCode)),
            minimum || string.IsNullOrWhiteSpace(party.ElectronicAddress)
                ? null
                : new XElement(
                    Ram + "URIUniversalCommunication",
                    new XElement(Ram + "URIID", new XAttribute("schemeID", party.ElectronicAddressScheme), party.ElectronicAddress)),
            (minimum && !isSeller) || string.IsNullOrWhiteSpace(party.VatId)
                ? null
                : new XElement(
                    Ram + "SpecifiedTaxRegistration",
                    new XElement(Ram + "ID", new XAttribute("schemeID", "VA"), Compact(party.VatId))));
    }

    private static XElement Delivery(EInvoice invoice) => new(
        Ram + "ApplicableHeaderTradeDelivery",
        invoice.Profile > EInvoiceProfile.FacturXMinimum && invoice.DeliveryDate is { } date
            ? new XElement(Ram + "ActualDeliverySupplyChainEvent", Date("OccurrenceDateTime", date))
            : null);

    private static XElement Settlement(EInvoice invoice, EInvoiceTotals totals)
    {
        var minimum = invoice.Profile == EInvoiceProfile.FacturXMinimum;
        var payment = minimum ? null : invoice.PaymentMeans;
        return new XElement(
            Ram + "ApplicableHeaderTradeSettlement",
            Optional("PaymentReference", payment?.Reference),
            Element("InvoiceCurrencyCode", invoice.CurrencyCode),
            PaymentMeans(invoice, payment),
            minimum ? null : totals.VatBreakdown.Select(entry => Breakdown(entry, invoice.ExemptionReason)),
            minimum ? null : invoice.Allowances.Select(item => AllowanceCharge(invoice, item, isCharge: false)),
            minimum ? null : invoice.Charges.Select(item => AllowanceCharge(invoice, item, isCharge: true)),
            minimum ? null : PaymentTerms(invoice),
            Summation(invoice, totals));
    }

    private static XElement? PaymentMeans(EInvoice invoice, EInvoicePaymentMeans? payment)
    {
        if (string.IsNullOrWhiteSpace(payment?.Iban))
        {
            return null;
        }

        return new XElement(
            Ram + "SpecifiedTradeSettlementPaymentMeans",
            // 58 is a SEPA credit transfer, which only exists in euro; 30 is any credit transfer.
            Element("TypeCode", invoice.CurrencyCode == "EUR" ? "58" : "30"),
            Wrap("PayeePartyCreditorFinancialAccount", "IBANID", Compact(payment.Iban)),
            invoice.Profile >= EInvoiceProfile.FacturXEN16931 && !string.IsNullOrWhiteSpace(payment.Bic)
                ? Wrap("PayeeSpecifiedCreditorFinancialInstitution", "BICID", Compact(payment.Bic))
                : null);
    }

    private static XElement Breakdown(EInvoiceVatBreakdown entry, string? exemptionReason)
    {
        var reverseCharge = entry.Category == EInvoiceVatCategory.ReverseCharge;
        var reason = entry.Category == EInvoiceVatCategory.Exempt ? exemptionReason : reverseCharge ? "Reverse charge" : null;
        return new XElement(
            Ram + "ApplicableTradeTax",
            Element("CalculatedAmount", Amount(entry.TaxAmount)),
            Element("TypeCode", "VAT"),
            Optional("ExemptionReason", reason),
            Element("BasisAmount", Amount(entry.BasisAmount)),
            Element("CategoryCode", CategoryCode(entry.Category)),
            reverseCharge ? Element("ExemptionReasonCode", "VATEX-EU-AE") : null,
            Element("RateApplicablePercent", Number(entry.Rate)));
    }

    private static XElement AllowanceCharge(EInvoice invoice, EInvoiceAllowanceCharge item, bool isCharge) => new(
        Ram + "SpecifiedTradeAllowanceCharge",
        new XElement(Ram + "ChargeIndicator", new XElement(Udt + "Indicator", isCharge ? "true" : "false")),
        item.Percent is { } percent
            ? new[]
            {
                Element("CalculationPercent", Number(percent)),
                Element("BasisAmount", Amount(EInvoiceAmounts.SameVatLineTotal(invoice, item))),
            }
            : null,
        Element("ActualAmount", Amount(EInvoiceAmounts.Of(invoice, item))),
        Element("Reason", item.Reason),
        TaxCategory("CategoryTradeTax", item.VatCategory, item.VatRate));

    private static XElement? PaymentTerms(EInvoice invoice)
    {
        var terms = invoice.PaymentMeans?.PaymentTerms;
        return string.IsNullOrWhiteSpace(terms) && invoice.DueDate is null
            ? null
            : new XElement(
                Ram + "SpecifiedTradePaymentTerms",
                Optional("Description", terms),
                invoice.DueDate is { } due ? Date("DueDateDateTime", due) : null);
    }

    private static XElement Summation(EInvoice invoice, EInvoiceTotals totals)
    {
        var minimum = invoice.Profile == EInvoiceProfile.FacturXMinimum;
        return new XElement(
            Ram + "SpecifiedTradeSettlementHeaderMonetarySummation",
            minimum ? null : Element("LineTotalAmount", Amount(totals.LineNetTotal)),
            minimum || totals.ChargeTotal == 0 ? null : Element("ChargeTotalAmount", Amount(totals.ChargeTotal)),
            minimum || totals.AllowanceTotal == 0 ? null : Element("AllowanceTotalAmount", Amount(totals.AllowanceTotal)),
            Element("TaxBasisTotalAmount", Amount(totals.TaxBasisTotal)),
            new XElement(Ram + "TaxTotalAmount", new XAttribute("currencyID", invoice.CurrencyCode), Amount(totals.TaxTotal)),
            Element("GrandTotalAmount", Amount(totals.GrandTotal)),
            Element("DuePayableAmount", Amount(totals.DuePayable)));
    }

    private static XElement TaxCategory(string name, EInvoiceVatCategory category, decimal rate) => new(
        Ram + name,
        Element("TypeCode", "VAT"),
        Element("CategoryCode", CategoryCode(category)),
        Element("RateApplicablePercent", Number(rate)));

    private static XElement Element(string name, string value) => new(Ram + name, value);

    private static XElement? Optional(string name, string? value) => string.IsNullOrWhiteSpace(value) ? null : Element(name, value);

    private static XElement Wrap(string name, string child, string value) => new(Ram + name, Element(child, value));

    private static XElement Date(string name, DateOnly date) => new(
        Ram + name,
        new XElement(Udt + "DateTimeString", new XAttribute("format", "102"), date.ToString("yyyyMMdd", CultureInfo.InvariantCulture)));

    private static string CategoryCode(EInvoiceVatCategory category) => category switch
    {
        EInvoiceVatCategory.ZeroRated => "Z",
        EInvoiceVatCategory.Exempt => "E",
        EInvoiceVatCategory.ReverseCharge => "AE",
        _ => "S",
    };

    private static string Compact(string value) => value.Replace(" ", string.Empty, StringComparison.Ordinal);

    private static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Price(decimal value) => value.ToString("0.00##########################", CultureInfo.InvariantCulture);

    private static string Number(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);
}
