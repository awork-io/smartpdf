using System.Text;
using System.Xml.Linq;
using SmartPdf.EInvoice;
using Xunit;

namespace SmartPdf.Tests.EInvoicing;

// Inside the namespace, so that the name wins over the namespace SmartPdf.EInvoice.
using EInvoice = SmartPdf.EInvoice.EInvoice;

public sealed class CiiXmlWriterTests
{
    private const string En16931 = "urn:cen.eu:en16931:2017";

    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";

    [Theory]
    [Spec("EINV-001/R2")]
    [InlineData(EInvoiceProfile.FacturXMinimum, "urn:factur-x.eu:1p0:minimum", null)]
    [InlineData(EInvoiceProfile.FacturXBasicWL, "urn:factur-x.eu:1p0:basicwl", null)]
    [InlineData(EInvoiceProfile.FacturXBasic, En16931 + "#compliant#urn:factur-x.eu:1p0:basic", null)]
    [InlineData(EInvoiceProfile.FacturXEN16931, En16931, null)]
    [InlineData(EInvoiceProfile.XRechnung30, En16931 + "#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0")]
    public void Context_NamesTheGuideline(EInvoiceProfile profile, string guideline, string? process)
    {
        var context = Parse(EInvoiceSamples.Create(profile)).Root!.Element(Rsm + "ExchangedDocumentContext")!;

        Assert.Equal(guideline, context.Element(Ram + "GuidelineSpecifiedDocumentContextParameter")!.Value);
        Assert.Equal(process, context.Element(Ram + "BusinessProcessSpecifiedDocumentContextParameter")?.Value);
    }

    [Theory]
    [Spec("EINV-001/R2")]
    [InlineData(EInvoiceProfile.FacturXMinimum, 0)]
    [InlineData(EInvoiceProfile.FacturXBasicWL, 0)]
    [InlineData(EInvoiceProfile.FacturXBasic, 2)]
    [InlineData(EInvoiceProfile.FacturXEN16931, 2)]
    [InlineData(EInvoiceProfile.XRechnung30, 2)]
    public void Lines_AreOnlyInProfilesThatHaveThem(EInvoiceProfile profile, int lines) =>
        Assert.Equal(lines, Parse(EInvoiceSamples.Create(profile)).Descendants(Ram + "IncludedSupplyChainTradeLineItem").Count());

    [Fact]
    [Spec("EINV-001/R2")]
    public void Settlement_HasTheSchemaOrderAndAmounts()
    {
        var invoice = EInvoiceSamples.Create() with { Allowances = [new EInvoiceAllowanceCharge { Reason = "Discount", Percent = 10, VatRate = 19 }] };

        var settlement = Parse(invoice).Descendants(Ram + "ApplicableHeaderTradeSettlement").Single();

        Assert.Equal(
            [
                "InvoiceCurrencyCode", "SpecifiedTradeSettlementPaymentMeans", "ApplicableTradeTax", "ApplicableTradeTax",
                "SpecifiedTradeAllowanceCharge", "SpecifiedTradePaymentTerms", "SpecifiedTradeSettlementHeaderMonetarySummation",
            ],
            settlement.Elements().Select(static e => e.Name.LocalName));
        Assert.Equal(
            [("LineTotalAmount", "409.90"), ("AllowanceTotalAmount", "36.00"), ("TaxBasisTotalAmount", "373.90"), ("TaxTotalAmount", "65.05"), ("GrandTotalAmount", "438.95"), ("DuePayableAmount", "438.95")],
            settlement.Element(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation")!.Elements().Select(static e => (e.Name.LocalName, e.Value)));
    }

    [Fact]
    [Spec("EINV-001/R2")]
    public void Output_IsDeterministicUtf8()
    {
        var first = CiiXmlWriter.Write(EInvoiceSamples.Create() with { InvoiceNumber = "Ü-1 & <2>" });
        var second = CiiXmlWriter.Write(EInvoiceSamples.Create() with { InvoiceNumber = "Ü-1 & <2>" });

        Assert.True(first.Succeeded);
        Assert.Empty(first.Diagnostics);
        Assert.Equal(first.Xml.ToArray(), second.Xml.ToArray());
        var text = Encoding.UTF8.GetString(first.Xml.Span);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', text);
        Assert.Contains("Ü-1 &amp; &lt;2&gt;", text, StringComparison.Ordinal);
    }

    [Fact]
    [Spec("EINV-001/R2")]
    public void IbanAndVatId_AreWrittenWithoutSpaces()
    {
        var sample = EInvoiceSamples.Create();
        var invoice = sample with
        {
            Seller = sample.Seller with { VatId = "DE 123 456 789" },
            PaymentMeans = sample.PaymentMeans! with { Iban = "DE89 3704 0044 0532 0130 00" },
        };

        var xml = Parse(invoice);

        Assert.Equal("DE89370400440532013000", xml.Descendants(Ram + "IBANID").Single().Value);
        Assert.Contains("DE123456789", xml.Descendants(Ram + "SpecifiedTaxRegistration").Select(static e => e.Value));
    }

    [Theory]
    [Spec("EINV-001/R2")]
    [MemberData(nameof(BrokenInvoices))]
    public void BrokenRules_AreReportedAndNoXmlIsReturned(string name, string code, string path)
    {
        var result = CiiXmlWriter.Write(Broken(name));

        Assert.False(result.Succeeded);
        Assert.Empty(result.Xml.ToArray());
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal((code, path), (diagnostic.Code, diagnostic.Path));
        Assert.Equal("EINV-001/R2", diagnostic.RequirementId);
        Assert.False(string.IsNullOrWhiteSpace(diagnostic.FixHint));
    }

    public static TheoryData<string, string, string> BrokenInvoices => new()
    {
        { "no number", "SPDF-EINV-001", "/invoiceNumber" },
        { "no seller name", "SPDF-EINV-001", "/seller/name" },
        { "no line name", "SPDF-EINV-001", "/lines/0/name" },
        { "bad country", "SPDF-EINV-002", "/buyer/address/countryCode" },
        { "bad currency", "SPDF-EINV-002", "/currencyCode" },
        { "bad scheme", "SPDF-EINV-002", "/buyer/electronicAddressScheme" },
        { "bad unit", "SPDF-EINV-002", "/lines/0/unitCode" },
        { "bad vat id", "SPDF-EINV-002", "/seller/vatId" },
        { "bad profile", "SPDF-EINV-002", "/profile" },
        { "bad type", "SPDF-EINV-002", "/typeCode" },
        { "no seller vat id", "SPDF-EINV-003", "/seller/vatId" },
        { "xr no buyer reference", "SPDF-EINV-004", "/buyerReference" },
        { "xr no contact", "SPDF-EINV-004", "/seller/contact" },
        { "xr no seller address", "SPDF-EINV-004", "/seller/electronicAddress" },
        { "xr no city", "SPDF-EINV-004", "/buyer/address/city" },
        { "xr no payment", "SPDF-EINV-004", "/paymentMeans/iban" },
        { "standard rate zero", "SPDF-EINV-005", "/lines/0/vatRate" },
        { "zero rated with rate", "SPDF-EINV-005", "/lines/0/vatRate" },
        { "exempt without reason", "SPDF-EINV-005", "/exemptionReason" },
        { "reverse charge without buyer vat id", "SPDF-EINV-005", "/buyer/vatId" },
        { "no lines", "SPDF-EINV-006", "/lines" },
        { "negative price", "SPDF-EINV-006", "/lines/0/netUnitPrice" },
        { "huge quantity", "SPDF-EINV-006", "/lines/0/quantity" },
        { "huge line amount", "SPDF-EINV-006", "/lines/0" },
        { "huge total", "SPDF-EINV-006", "/lines" },
        { "percent above 100", "SPDF-EINV-006", "/allowances/0/percent" },
        { "allowance without reason", "SPDF-EINV-007", "/allowances/0/reason" },
        { "allowance with amount and percent", "SPDF-EINV-007", "/allowances/0" },
        { "charge for unknown rate", "SPDF-EINV-007", "/charges/0/vatRate" },
        { "control character", "SPDF-EINV-008", "/lines/0/description" },
        { "lone surrogate", "SPDF-EINV-008", "/seller/name" },
        { "no due date or terms", "SPDF-EINV-009", "/dueDate" },
    };

    private static EInvoice Broken(string name)
    {
        var valid = EInvoiceSamples.Create();
        var xr = EInvoiceSamples.Create(EInvoiceProfile.XRechnung30);
        EInvoice WithLine(Func<EInvoiceLine, EInvoiceLine> change) => valid with { Lines = [change(valid.Lines[0]), valid.Lines[1]] };
        var discount = new EInvoiceAllowanceCharge { Reason = "Discount", Amount = 1, VatRate = 19 };

        return name switch
        {
            "no number" => valid with { InvoiceNumber = " " },
            "no seller name" => valid with { Seller = valid.Seller with { Name = "" } },
            "no line name" => WithLine(static l => l with { Name = "" }),
            "bad country" => valid with { Buyer = valid.Buyer with { Address = valid.Buyer.Address with { CountryCode = "Germany" } } },
            "bad currency" => valid with { CurrencyCode = "EURO" },
            "bad scheme" => valid with { Buyer = valid.Buyer with { ElectronicAddressScheme = "email" } },
            "bad unit" => WithLine(static l => l with { UnitCode = "hours" }),
            "bad vat id" => valid with { Seller = valid.Seller with { VatId = "123456789" } },
            "bad profile" => valid with { Profile = (EInvoiceProfile)99 },
            "bad type" => valid with { TypeCode = (EInvoiceTypeCode)99 },
            "no seller vat id" => valid with { Seller = valid.Seller with { VatId = null } },
            "xr no buyer reference" => xr with { BuyerReference = null },
            "xr no contact" => xr with { Seller = xr.Seller with { Contact = null } },
            "xr no seller address" => xr with { Seller = xr.Seller with { ElectronicAddress = null } },
            "xr no city" => xr with { Buyer = xr.Buyer with { Address = xr.Buyer.Address with { City = null } } },
            "xr no payment" => xr with { PaymentMeans = xr.PaymentMeans! with { Iban = null } },
            "standard rate zero" => WithLine(static l => l with { VatRate = 0 }),
            "zero rated with rate" => WithLine(static l => l with { VatCategory = EInvoiceVatCategory.ZeroRated }),
            "exempt without reason" => WithLine(static l => l with { VatCategory = EInvoiceVatCategory.Exempt, VatRate = 0 }),
            "reverse charge without buyer vat id" => WithLine(static l => l with { VatCategory = EInvoiceVatCategory.ReverseCharge, VatRate = 0 }) with
            {
                Buyer = valid.Buyer with { VatId = null },
            },
            "no lines" => valid with { Lines = [] },
            "negative price" => WithLine(static l => l with { NetUnitPrice = -1 }),
            "huge quantity" => WithLine(static l => l with { Quantity = decimal.MaxValue }),
            "huge line amount" => WithLine(static l => l with { Quantity = 10_000_000, NetUnitPrice = 10_000_000 }),
            "huge total" => valid with
            {
                Lines = [.. valid.Lines.Select(static l => l with { Quantity = 1_000_000, NetUnitPrice = 600_000 })],
            },
            "percent above 100" => valid with { Allowances = [discount with { Amount = null, Percent = 101 }] },
            "allowance without reason" => valid with { Allowances = [discount with { Reason = "" }] },
            "allowance with amount and percent" => valid with { Allowances = [discount with { Percent = 3 }] },
            "charge for unknown rate" => valid with { Charges = [discount with { VatRate = 16 }] },
            "control character" => WithLine(static l => l with { Description = "a\u0001b" }),
            "lone surrogate" => valid with { Seller = valid.Seller with { Name = "a\ud800" } },
            "no due date or terms" => valid with { DueDate = null, PaymentMeans = valid.PaymentMeans! with { PaymentTerms = null } },
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown case."),
        };
    }

    private static XDocument Parse(EInvoice invoice)
    {
        var result = CiiXmlWriter.Write(invoice);
        Assert.Empty(result.Diagnostics);
        return XDocument.Load(new MemoryStream(result.Xml.ToArray()));
    }
}
