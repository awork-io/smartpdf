// NativeAOT smoke test: a PDF/A-3b + PDF/UA-1 + Factur-X invoice from C# and from JSON, and an SVG import.
// Usage: AotSmoke [output.pdf]. Exit code 0 means every check passed.
using System.Globalization;
using System.Runtime.CompilerServices;
using SmartPdf;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Json;
using SmartPdf.Core.Model;
using SmartPdf.EInvoice;
using SmartPdf.Svg;

var graphic = SvgDocument.Parse(
    """
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 40">
      <rect width="40" height="40" rx="10" fill="#312e81"/>
      <path d="M10 28 L18 18 L24 23 L32 12" fill="none" stroke="#a5b4fc" stroke-width="3" stroke-linecap="round"/>
      <circle cx="80" cy="20" r="14" fill="teal" fill-opacity="0.6"/>
    </svg>
    """);

var invoice = new EInvoice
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
    Sections =
    [
        new Section
        {
            Content =
            [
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
Check(graphic.Diagnostics.Count == 0 && graphic.Commands.Count > 0, "SVG import reported: " + Describe(graphic.Diagnostics));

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
