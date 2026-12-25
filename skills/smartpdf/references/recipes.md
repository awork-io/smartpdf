# SmartPdf — Feature Recipes

## 1. ZUGFeRD 2.3 / Factur-X EN 16931 & XRechnung 3.0 (`SmartPdf.EInvoice`)

```csharp
using SmartPdf;
using SmartPdf.Core.Model;
using SmartPdf.EInvoice;

var invoice = new Invoice
{
    Profile = EInvoiceProfile.FacturXEN16931, // or EInvoiceProfile.XRechnung30
    InvoiceNumber = "INV-2026-0042",
    IssueDate = new DateOnly(2026, 12, 18),
    DueDate = new DateOnly(2027, 1, 15),
    CurrencyCode = "EUR",
    BuyerReference = "04011000-12345-67", // Leitweg-ID (required for XRechnung)
    Seller = new EInvoiceParty
    {
        Name = "Nordlicht Studio GmbH",
        VatId = "DE318442907",
        ElectronicAddress = "billing@nordlicht.example",
        ElectronicAddressScheme = "EM",
        Contact = new EInvoiceContact { Name = "Accounting", Telephone = "+49 40 123456", Email = "billing@nordlicht.example" },
        Address = new EInvoiceAddress { Street = "Speicherstadt 12", PostalCode = "20457", City = "Hamburg", CountryCode = "DE" },
    },
    Buyer = new EInvoiceParty
    {
        Name = "Aurora Logistics AG",
        ElectronicAddress = "ap@aurora.example",
        ElectronicAddressScheme = "EM",
        Address = new EInvoiceAddress { Street = "Hafenstraße 48", PostalCode = "28217", City = "Bremen", CountryCode = "DE" },
    },
    PaymentMeans = new EInvoicePaymentMeans { Iban = "DE89370400440532013000", Bic = "COBADEFFXXX" },
    Lines =
    [
        new EInvoiceLine { Id = "1", Name = "Discovery workshop", Quantity = 2, UnitCode = "DAY", NetUnitPrice = 1450m, VatRate = 19m },
    ],
};

// The pages of the invoice. They must show the same data as the XML.
var visualDoc = new PdfDocument
{
    Title = "Invoice INV-2026-0042",
    Language = "en-GB",
    Sections = [new Section { Content = [new Heading(1, "Invoice INV-2026-0042")] }],
};

// Attaches factur-x.xml, sets PdfA3b + FacturXMetadata automatically:
var hybridDoc = visualDoc.WithEInvoice(invoice);
hybridDoc.Save("invoice-facturx.pdf");

// Or standalone XRechnung 3.0 XML:
var xmlResult = CiiXmlWriter.Write(invoice with { Profile = EInvoiceProfile.XRechnung30 });
```

## 2. Accessible AcroForms (PDF/A-2b + PDF/UA-1)

```csharp
using SmartPdf.Core.Model;

var form = new Section
{
    Content =
    [
        new TextField("customer_name") { Label = "Full name", Placeholder = "Jane Doe", Required = true, Width = 240 },
        new CheckBox("accept_terms") { Label = "I accept the terms", Checked = true },
        new Dropdown("country") { Label = "Country", Options = ["Germany", "Austria", "Switzerland"], Selected = "Germany", Width = 200 },
    ],
};
```

## 3. AES-256 PDF 2.0 Encryption (Pure Managed, Blazor WASM Safe)

```csharp
using System.Security.Cryptography;
using SmartPdf;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;

var options = new RenderOptions
{
    Encryption = new PdfEncryption
    {
        Seed = RandomNumberGenerator.GetBytes(32),
        UserPassword = "open-password",
        OwnerPassword = "owner-password",
        Permissions = PdfPermissions.Print | PdfPermissions.Copy,
    },
};
doc.Save("encrypted.pdf", options);
```

## 4. PAdES B-B Digital Signatures (`SmartPdf.Signatures`)

```csharp
using System.Security.Cryptography.X509Certificates;
using SmartPdf;
using SmartPdf.Signatures;

using var certificate = X509CertificateLoader.LoadPkcs12FromFile("signer.pfx", "password");
var rendered = doc.Render();
var signed = PdfSigner.Sign(
    rendered.Revision!,
    certificate,
    new SignatureOptions
    {
        SigningTime = DateTimeOffset.UtcNow,
        Reason = "Approved",
        Location = "Hamburg",
    });
File.WriteAllBytes("signed.pdf", signed.Bytes.ToArray());
```

## 5. SVG Logo as a Vector Image

The `SmartPdf` package takes SVG resources in `Image` with no setup.

```csharp
using System.Text;
using SmartPdf;
using SmartPdf.Core.Model;

var doc = new PdfDocument
{
    Title = "Letterhead",
    Language = "en-US",
    Resources = [new("logo", ResourceSource.Inline(Encoding.UTF8.GetBytes(svgXml)))],
    Sections =
    [
        new Section
        {
            Header = new Image("logo") { Alt = AltText.Decorative, Width = Length.Mm(30) },
            Content = [new Image("logo") { Alt = "Company logo", Width = Length.Mm(60) }],
        },
    ],
};

var result = doc.Render(); // SVG features that are dropped show up as SPDF-SVG-* warnings
```

With `SmartPdf.Core` only, reference `SmartPdf.Svg` and allow SVG in the options:

```csharp
using SmartPdf.Core.Layout;
using SmartPdf.Svg;

// Add a font: DefaultFont = ...
var options = new RenderOptions().WithSvg();
var result = SmartPdfRenderer.Render(doc, options);
```

## 6. Merge, Stamp a Logo, then Sign

```csharp
using System.Security.Cryptography.X509Certificates;
using SmartPdf;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Signatures;

var merged = Pdf.Merge(File.ReadAllBytes("contract.pdf"), File.ReadAllBytes("appendix.pdf"));
foreach (var problem in merged.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
{
    Console.WriteLine($"{problem.Code} {problem.Path}: {problem.Message}"); // e.g. SPDF-OPS-001 /pdfs/1
}

// A logo top right on the first page only, behind the page content.
var stamped = Pdf.Stamp(
    merged.Pdf,
    new Positioned(new Image("logo") { Alt = AltText.Decorative, Width = Length.Mm(30) }) { Anchor = Anchor.TopRight, X = 24, Y = 24 },
    new StampOptions
    {
        Layer = StampLayer.Background,
        Pages = [1],
        Resources = [new("logo", ResourceSource.Inline(File.ReadAllBytes("logo.svg")))],
    });

using var certificate = X509CertificateLoader.LoadPkcs12FromFile("signer.pfx", "password");
var signed = PdfSigner.Sign(stamped.Revision!, certificate, new SignatureOptions { SigningTime = DateTimeOffset.UtcNow });
using var output = File.Create("contract-signed.pdf");
signed.WriteTo(output);
```

## 7. Factur-X from an Existing Invoice PDF

```csharp
using SmartPdf;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;

var original = File.ReadAllBytes("billing-provider-invoice.pdf");
var xml = File.ReadAllBytes("factur-x.xml"); // or CiiXmlWriter.Write(invoice).Xml from SmartPdf.EInvoice

// Defaults: factur-x.xml, link Print flags fixed, result checked for PDF/A-3b.
var result = Pdf.AttachFacturX(original, xml, FacturXConformanceLevel.EN16931, new AttachFacturXOptions { DocumentType = "INVOICE" });
foreach (var problem in result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
{
    Console.WriteLine($"{problem.Code} {problem.Path}: {problem.Message}"); // e.g. SPDF-PDFA-005: a font is not embedded
}

var read = Pdf.ReadFacturX(result.Pdf);
var same = read.Succeeded && read.Profile == FacturXConformanceLevel.EN16931 && read.Xml.Span.SequenceEqual(xml);
```
