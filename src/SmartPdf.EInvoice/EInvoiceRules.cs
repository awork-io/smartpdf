using System.Collections.Frozen;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.EInvoice;

/// <summary>Finds what would make the XML of an invoice invalid. Paths are JSON Pointers into the invoice.</summary>
internal sealed partial class EInvoiceRules
{
    private readonly Invoice _invoice;
    private readonly List<Diagnostic> _diagnostics = [];

    private EInvoiceRules(Invoice invoice) => _invoice = invoice;

    private bool IsXRechnung => _invoice.Profile == EInvoiceProfile.XRechnung30;

    internal static IReadOnlyList<Diagnostic> Check(Invoice invoice)
    {
        var rules = new EInvoiceRules(invoice);
        rules.Header();
        rules.Party(invoice.Seller, "/seller");
        rules.Party(invoice.Buyer, "/buyer");
        rules.Seller();
        rules.Lines();
        rules.AllowancesAndCharges(invoice.Allowances, "/allowances");
        rules.AllowancesAndCharges(invoice.Charges, "/charges");
        rules.Vat();
        rules.Totals();
        rules.Payment();
        return rules._diagnostics;
    }

    private void Header()
    {
        if (!Enum.IsDefined(_invoice.Profile))
        {
            Report("SPDF-EINV-002", "/profile", "The profile is unknown.", "Use a value of EInvoiceProfile.");
        }

        if (!Enum.IsDefined(_invoice.TypeCode))
        {
            Report("SPDF-EINV-002", "/typeCode", "The document type is unknown.", "Use CommercialInvoice or CreditNote.");
        }

        Required(_invoice.InvoiceNumber, "/invoiceNumber", "The invoice number is missing.");
        Code(_invoice.CurrencyCode, EInvoiceCodes.Currencies, "/currencyCode", "currency", "Use an ISO 4217 code such as EUR.");
        Text(_invoice.BuyerReference, "/buyerReference");
        Text(_invoice.PurchaseOrderReference, "/purchaseOrderReference");
        Text(_invoice.ExemptionReason, "/exemptionReason");
        if (IsXRechnung && IsBlank(_invoice.BuyerReference))
        {
            Report("SPDF-EINV-004", "/buyerReference", "XRechnung requires the buyer reference (BR-DE-15).", "Set the Leitweg-ID the buyer gave you.");
        }
    }

    private void Party(EInvoiceParty party, string path)
    {
        Required(party.Name, path + "/name", "The name of the party is missing.");
        Code(party.Address.CountryCode, EInvoiceCodes.Countries, path + "/address/countryCode", "country", "Use an ISO 3166-1 code such as DE.");
        Text(party.Address.Street, path + "/address/street");
        Text(party.Address.City, path + "/address/city");
        Text(party.Address.PostalCode, path + "/address/postalCode");
        Text(party.ElectronicAddress, path + "/electronicAddress");

        if (!IsBlank(party.VatId))
        {
            var vatId = party.VatId!.Replace(" ", string.Empty, StringComparison.Ordinal);
            var prefix = vatId.Length > 2 ? vatId[..2] : string.Empty;
            if (!VatIdForm().IsMatch(vatId) || !(prefix == "EL" || EInvoiceCodes.Countries.Contains(prefix)))
            {
                Report("SPDF-EINV-002", path + "/vatId", $"'{party.VatId}' is not a VAT ID.", "Start with the country code, for example DE123456789.");
            }
        }

        if (!IsBlank(party.ElectronicAddress))
        {
            Code(party.ElectronicAddressScheme, EInvoiceCodes.AddressSchemes, path + "/electronicAddressScheme", "address scheme", "Use EM for email or 0204 for a Leitweg-ID.");
        }

        if (party.Contact is { } contact)
        {
            Required(contact.Name, path + "/contact/name", "The contact needs a name.");
            Required(contact.Telephone, path + "/contact/telephone", "The contact needs a telephone number.");
            Required(contact.Email, path + "/contact/email", "The contact needs an email address.");
        }

        if (!IsXRechnung)
        {
            return;
        }

        if (IsBlank(party.ElectronicAddress))
        {
            Report("SPDF-EINV-004", path + "/electronicAddress", "XRechnung requires an electronic address.", "Set an email address or Leitweg-ID and its scheme.");
        }

        if (IsBlank(party.Address.City))
        {
            Report("SPDF-EINV-004", path + "/address/city", "XRechnung requires the city.", "Set City.");
        }

        if (IsBlank(party.Address.PostalCode))
        {
            Report("SPDF-EINV-004", path + "/address/postalCode", "XRechnung requires the post code.", "Set PostalCode.");
        }
    }

    private void Seller()
    {
        if (IsBlank(_invoice.Seller.VatId))
        {
            Report("SPDF-EINV-003", "/seller/vatId", "The seller has no VAT ID.", "Set the seller's VatId, for example DE123456789.");
        }

        if (IsXRechnung && _invoice.Seller.Contact is null)
        {
            Report("SPDF-EINV-004", "/seller/contact", "XRechnung requires a seller contact (BR-DE-2).", "Set Contact with name, telephone and email.");
        }
    }

    private void Lines()
    {
        if (_invoice.Lines.Count == 0)
        {
            Report("SPDF-EINV-006", "/lines", "The invoice has no lines.", "Add at least one line.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < _invoice.Lines.Count; i++)
        {
            var line = _invoice.Lines[i];
            var path = string.Create(CultureInfo.InvariantCulture, $"/lines/{i}");
            Required(line.Id, path + "/id", "The line has no id.");
            if (!IsBlank(line.Id) && !ids.Add(line.Id))
            {
                Report("SPDF-EINV-001", path + "/id", $"The line id '{line.Id}' is used twice.", "Give every line its own id.");
            }

            Required(line.Name, path + "/name", "The line has no name.");
            Text(line.Description, path + "/description");
            if (!UnitCodeForm().IsMatch(line.UnitCode ?? string.Empty))
            {
                Report("SPDF-EINV-002", path + "/unitCode", $"'{line.UnitCode}' is not a unit code.", "Use a UN/ECE Rec 20 code such as C62, HUR or DAY.");
            }

            Range(line.Quantity, path + "/quantity");
            Range(line.NetUnitPrice, path + "/netUnitPrice");
            if (line.NetUnitPrice < 0)
            {
                Report("SPDF-EINV-006", path + "/netUnitPrice", "A price cannot be negative (BR-27).", "Make the quantity negative instead.");
            }

            if (EInvoiceAmounts.InRange(line.Quantity) && EInvoiceAmounts.InRange(line.NetUnitPrice)
                && !EInvoiceAmounts.InRange(line.Quantity * line.NetUnitPrice))
            {
                Report("SPDF-EINV-006", path, "The line amount is out of range.", "Use amounts up to one trillion.");
            }

            VatRate(line.VatCategory, line.VatRate, path);
        }
    }

    private void AllowancesAndCharges(NodeList<EInvoiceAllowanceCharge> items, string collection)
    {
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var path = string.Create(CultureInfo.InvariantCulture, $"{collection}/{i}");
            Text(item.Reason, path + "/reason");
            if (IsBlank(item.Reason))
            {
                Report("SPDF-EINV-007", path + "/reason", "An allowance or charge needs a reason (BR-33, BR-38).", "Set Reason.");
            }

            if (item.Amount is null == item.Percent is null)
            {
                Report("SPDF-EINV-007", path, "Exactly one of amount and percent is needed.", "Set Amount or Percent.");
            }

            if (item.Amount is { } amount)
            {
                NotNegative(amount, path + "/amount");
            }

            if (item.Percent is { } percent)
            {
                NotNegative(percent, path + "/percent");
                if (percent > 100)
                {
                    Report("SPDF-EINV-006", path + "/percent", "A percent is at most 100.", "Use a value from 0 to 100, or set Amount.");
                }
            }

            if (item.Amount is null && !EInvoiceAmounts.InRange(EInvoiceAmounts.Of(_invoice, item)))
            {
                Report("SPDF-EINV-006", path, "The computed amount is out of range.", "Use amounts up to one trillion.");
            }

            if (!_invoice.Lines.Any(line => line.VatCategory == item.VatCategory && line.VatRate == item.VatRate))
            {
                Report("SPDF-EINV-007", path + "/vatRate", "No line has this VAT category and rate.", "Use the category and rate of the lines it applies to.");
            }
        }
    }

    private void VatRate(EInvoiceVatCategory category, decimal rate, string path)
    {
        if (!Enum.IsDefined(category))
        {
            Report("SPDF-EINV-002", path + "/vatCategory", "The VAT category is unknown.", "Use a value of EInvoiceVatCategory.");
            return;
        }

        if (!EInvoiceAmounts.InPercentRange(rate))
        {
            Report("SPDF-EINV-006", path + "/vatRate", "A VAT rate is at most 100 percent.", "Give the rate in percent, for example 19.");
        }

        if (category == EInvoiceVatCategory.Standard && rate <= 0)
        {
            Report("SPDF-EINV-005", path + "/vatRate", "The standard category needs a rate above zero (BR-S-05).", "Set the rate, or use ZeroRated, Exempt or ReverseCharge.");
        }
        else if (category != EInvoiceVatCategory.Standard && rate != 0)
        {
            Report("SPDF-EINV-005", path + "/vatRate", "This VAT category has the rate zero.", "Set VatRate to 0, or use Standard.");
        }
    }

    private void Vat()
    {
        if (_invoice.Lines.Any(static line => line.VatCategory == EInvoiceVatCategory.Exempt) && IsBlank(_invoice.ExemptionReason))
        {
            Report("SPDF-EINV-005", "/exemptionReason", "Exempt lines need a reason (BR-E-10).", "Say why no VAT is charged.");
        }

        if (_invoice.Lines.Any(static line => line.VatCategory == EInvoiceVatCategory.ReverseCharge) && IsBlank(_invoice.Buyer.VatId))
        {
            Report("SPDF-EINV-005", "/buyer/vatId", "Reverse charge needs the buyer's VAT ID (BR-AE-02).", "Set the buyer's VatId.");
        }
    }

    // Numbers that are each in range can still add up to more.
    private void Totals()
    {
        var totals = EInvoiceTotals.Calculate(_invoice);
        IEnumerable<decimal> amounts =
        [
            totals.LineNetTotal,
            totals.AllowanceTotal,
            totals.ChargeTotal,
            totals.TaxBasisTotal,
            totals.TaxTotal,
            totals.GrandTotal,
            .. totals.VatBreakdown.SelectMany(static entry => new[] { entry.BasisAmount, entry.TaxAmount }),
        ];
        if (!amounts.All(EInvoiceAmounts.InRange))
        {
            Report("SPDF-EINV-006", "/lines", "The invoice total is out of range.", "Use amounts up to one trillion.");
        }
    }

    private void Payment()
    {
        var payment = _invoice.PaymentMeans;
        Text(payment?.Iban, "/paymentMeans/iban");
        Text(payment?.Bic, "/paymentMeans/bic");
        Text(payment?.PaymentTerms, "/paymentMeans/paymentTerms");
        Text(payment?.Reference, "/paymentMeans/reference");

        if (IsXRechnung && IsBlank(payment?.Iban))
        {
            Report("SPDF-EINV-004", "/paymentMeans/iban", "XRechnung requires payment instructions (BR-DE-1).", "Set the IBAN to pay to.");
        }

        // MINIMUM carries neither date nor terms.
        if (_invoice.Profile != EInvoiceProfile.FacturXMinimum && _invoice.DueDate is null && IsBlank(payment?.PaymentTerms)
            && EInvoiceTotals.Calculate(_invoice).DuePayable > 0)
        {
            Report("SPDF-EINV-009", "/dueDate", "An amount is due, but there is no due date or payment terms (BR-CO-25).", "Set DueDate or PaymentTerms.");
        }
    }

    private void Required(string? value, string path, string message)
    {
        if (IsBlank(value))
        {
            Report("SPDF-EINV-001", path, message, "Set a value.");
        }
        else
        {
            Text(value, path);
        }
    }

    private void Code(string? value, FrozenSet<string> codes, string path, string kind, string fixHint)
    {
        if (value is null || !codes.Contains(value))
        {
            Report("SPDF-EINV-002", path, $"'{value}' is not a {kind} code.", fixHint);
        }
    }

    private void Text(string? value, string path)
    {
        for (var i = 0; i < (value?.Length ?? 0); i++)
        {
            if (i + 1 < value!.Length && XmlConvert.IsXmlSurrogatePair(value[i + 1], value[i]))
            {
                i++;
            }
            else if (!XmlConvert.IsXmlChar(value[i]))
            {
                Report("SPDF-EINV-008", path, "The text has a character that XML cannot hold.", "Remove control characters and unpaired surrogates.");
                return;
            }
        }
    }

    private void Range(decimal value, string path)
    {
        if (!EInvoiceAmounts.InRange(value))
        {
            Report("SPDF-EINV-006", path, "The number is out of range.", "Use a value up to one trillion.");
        }
    }

    private void NotNegative(decimal value, string path)
    {
        Range(value, path);
        if (value < 0)
        {
            Report("SPDF-EINV-006", path, "The value cannot be negative.", "Move it to the other list: allowances or charges.");
        }
    }

    private void Report(string code, string path, string message, string fixHint) => _diagnostics.Add(new Diagnostic
    {
        Code = code,
        Severity = DiagnosticSeverity.Error,
        Path = path,
        Message = message,
        FixHint = fixHint,
        RequirementId = "EINV-001/R2",
    });

    private static bool IsBlank(string? value) => string.IsNullOrWhiteSpace(value);

    [GeneratedRegex(@"^[A-Z0-9]{2}[A-Z0-9+*]{2,13}\z")]
    private static partial Regex VatIdForm();

    [GeneratedRegex(@"^[A-Z0-9]{2,3}\z")]
    private static partial Regex UnitCodeForm();
}
