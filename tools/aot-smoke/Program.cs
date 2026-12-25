// NativeAOT smoke test: a PDF/A-3b + PDF/UA-1 + Factur-X invoice with an SVG logo, from C# and from JSON.
// Usage: AotSmoke [output.pdf]. Exit code 0 means every check passed.
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using SmartPdf;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Json;
using SmartPdf.Core.Model;
using SmartPdf.EInvoice;
using SmartPdf.Svg;

const string logo = """
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 40">
      <linearGradient id="g"><stop offset="0" stop-color="#312e81"/><stop offset="1" stop-color="#6366f1"/></linearGradient>
      <rect width="40" height="40" rx="10" fill="url(#g)"/>
      <path d="M10 28 L18 18 L24 23 L32 12" fill="none" stroke="#a5b4fc" stroke-width="3" stroke-linecap="round"/>
      <circle cx="80" cy="20" r="14" fill="teal" fill-opacity="0.6"/>
    </svg>
    """;

var graphic = SvgDocument.Parse(logo);

var invoice = new Invoice
{
    Profile = EInvoiceProfile.FacturXEN16931,
    InvoiceNumber = "AOT-2026-0001",
    IssueDate = new DateOnly(2026, 12, 18),
    DueDate = new DateOnly(2027, 1, 15),
    DeliveryDate = new DateOnly(2026, 12, 18),
    CurrencyCode = "EUR",
    Seller = new EInvoiceParty
    {
        Name = "Nordlicht Studio GmbH",
        Address = new EInvoiceAddress { Street = "Speicherstadt 12", PostalCode = "20457", City = "Hamburg", CountryCode = "DE" },
        VatId = "DE318442907",
    },
    Buyer = new EInvoiceParty
    {
        Name = "Aurora Logistics AG",
        Address = new EInvoiceAddress { Street = "Hafenstraße 48", PostalCode = "28217", City = "Bremen", CountryCode = "DE" },
    },
    PaymentMeans = new EInvoicePaymentMeans { Iban = "DE89370400440532013000", PaymentTerms = "Due within 28 days." },
    Lines = [new EInvoiceLine { Id = "1", Name = "Native compilation check", Quantity = 2, NetUnitPrice = 450m, VatRate = 19 }],
};

var document = new PdfDocument
{
    Title = "Invoice AOT-2026-0001",
    Language = "en-GB",
    Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
    Resources = [new("logo", ResourceSource.Inline(Encoding.UTF8.GetBytes(logo)))],
    Sections =
    [
        new Section
        {
            Content =
            [
                new Image("logo") { Alt = "Nordlicht Studio", Width = Length.Mm(30) },
                new Heading(1, "Invoice AOT-2026-0001"),
                new Paragraph(["Nordlicht Studio GmbH bills ", new Strong("Aurora Logistics AG"), "."]),
                new Table(
                [
                    new TableRow(["Description", "Quantity", "Net amount"]),
                    new TableRow(["Native compilation check", "2", "900.00 EUR"]),
                    new TableRow(["VAT 19 %", "", "171.00 EUR"]),
                    new TableRow(["Total due", "", "1071.00 EUR"]),
                ])
                {
                    HeaderRows = 1,
                },
                new List(["Payable by 15 January 2027.", "Quote the invoice number."]),
            ],
        },
    ],
}.WithEInvoice(invoice);

var result = document.Render();
var fromJson = SmartPdfJson.FromJson(SmartPdfJson.ToJson(document)).Render();

var failures = new List<string>();
Check(!RuntimeFeature.IsDynamicCodeSupported, "This is not a NativeAOT build; publish the project and run the native binary.");
Check(result.Succeeded && result.Diagnostics.Count == 0, "Rendering reported: " + Describe(result.Diagnostics));
Check(result.Pdf.Span.StartsWith("%PDF-"u8), "The output has no %PDF- header.");
Check(result.Pdf.Span.SequenceEqual(fromJson.Pdf.Span), "The JSON round trip rendered different bytes.");
Check(result.Pdf.Span.IndexOf("/Fm1 "u8) > 0, "The SVG logo was not painted.");
Check(graphic.Diagnostics.Count == 0 && graphic.Commands.Count > 0, "SVG import reported: " + Describe(graphic.Diagnostics));

// An invoice from another system becomes Factur-X: rewrite, XMP read with XML, PDF/A check.
var plain = (document with { Conformance = [], FacturX = null, Attachments = [] }).Render();
var xml = CiiXmlWriter.Write(invoice).Xml;
var attached = Pdf.AttachFacturX(plain.Pdf, xml);
var read = Pdf.ReadFacturX(attached.Pdf);
Check(attached.Succeeded, "AttachFacturX reported: " + Describe(attached.Diagnostics));
Check(read.Profile == FacturXConformanceLevel.EN16931 && read.Xml.Span.SequenceEqual(xml.Span), "ReadFacturX: " + Describe(read.Diagnostics));
Check(Pdf.CheckPdfA3b(plain.Pdf).Count > 0, "CheckPdfA3b accepted a file that is not PDF/A.");

if (args.Length > 0 && result.Succeeded)
{
    result.Save(args[0]);
}

Console.WriteLine(string.Create(
    CultureInfo.InvariantCulture,
    $"SmartPdf AOT smoke: {result.Pdf.Length} bytes, {result.Layout.Pages.Count} page(s), SVG {graphic.Width}x{graphic.Height} with {graphic.Commands.Count} command(s), {failures.Count} failure(s)."));
foreach (var failure in failures)
{
    Console.Error.WriteLine(failure);
}

return failures.Count == 0 ? 0 : 1;

void Check(bool passed, string failure)
{
    if (!passed)
    {
        failures.Add(failure);
    }
}

static string Describe(IEnumerable<Diagnostic> diagnostics) =>
    string.Join("; ", diagnostics.Select(static d => $"{d.Code} {d.Path}: {d.Message}"));
