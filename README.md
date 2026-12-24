# SmartPdf

A **100% pure managed .NET** PDF creation library with an agent-friendly declarative AST, 1:1 JSON parity, and validator-driven coverage of modern PDF standards.

## Quick Start

Reference `src/SmartPdf` (engine plus Noto Sans Regular and Bold). No font setup:

```csharp
using SmartPdf;
using SmartPdf.Core.Model;

var doc = new PdfDocument { Title = "Hello", Language = "en", Sections = [new() { Content =
    [new Heading(1, "Hello"), new Paragraph(["Made with ", new Strong("SmartPdf"), "."])] }] };
doc.Save("hello.pdf"); // or: var result = doc.Render(); result.WriteTo(stream);
```

The same document as JSON, for `Pdf.RenderJson(json)`:

```json
{"title": "Hello", "language": "en", "sections": [{"content": [
  {"type": "heading", "level": 1, "text": "Hello"},
  {"type": "paragraph", "inlines": ["Made with ", {"type": "strong", "inlines": ["SmartPdf"]}, "."]}
]}]}
```

For archival and accessible output, set `Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1]`
(namespace `SmartPdf.Core.Conformance`). Problems with the document are returned in `Diagnostics`, not thrown.

## E-Invoices

Reference `src/SmartPdf.EInvoice` to turn a document into a ZUGFeRD / Factur-X or XRechnung invoice:

```csharp
using SmartPdf.EInvoice;

var invoice = new EInvoice
{
    Profile = EInvoiceProfile.FacturXEN16931,
    InvoiceNumber = "RE-1", IssueDate = new(2026, 12, 1), DueDate = new(2026, 12, 31), CurrencyCode = "EUR",
    Seller = new() { Name = "Seller GmbH", VatId = "DE123456789", Address = new() { CountryCode = "DE", PostalCode = "20095", City = "Hamburg" } },
    Buyer = new() { Name = "Buyer AG", Address = new() { CountryCode = "DE", PostalCode = "28195", City = "Bremen" } },
    Lines = [new() { Id = "1", Name = "Consulting", Quantity = 3, UnitCode = "HUR", NetUnitPrice = 120, VatRate = 19 }],
};

doc.WithEInvoice(invoice).Save("invoice.pdf");   // hybrid PDF/A-3b with factur-x.xml
var xml = CiiXmlWriter.Write(invoice);           // or only the XML: xml.Xml, xml.Diagnostics
```

The pages of `doc` are yours: they must show the same invoice as the data.

## Principles

- **Pure managed .NET (BCL only):** Zero native binaries (no SkiaSharp, HarfBuzz, libpng, or QPDF at runtime). NativeAOT-compatible, runs anywhere .NET runs.
- **Permissive open source:** Apache-2.0 licensed. Zero AGPL or dual-licensed commercial runtime dependencies.
- **Creation-first:** Optimized for generating clean, deterministic PDF 1.7 / 2.0 documents, with a low-level COS model kept clean enough to add a reader later.
- **Declarative AST + JSON parity:** Immutable C# records + collection expressions (`[...]`) with an identical JSON Schema representation, structured diagnostics, and inspectable layout telemetry.
- **Standards by default:** PDF/A-2b/3b/4 and PDF/UA-1/2 (tagged accessibility) are designed into the core architecture and verified continuously by external validators (`qpdf`, `veraPDF`, `pdftotext`, Arlington, Mustang).

## Documentation

- [TODO.md](TODO.md) — Living progress log, active milestone queue, and agent handoff notes.
- [AGENTS.md](AGENTS.md) — Rules, commands, and workflow for contributors and AI coding agents.
- [Architecture](docs/architecture.md) — Single-core layered design, namespace DAG, and rendering pipeline.
- [API Design](docs/api-design.md) — Declarative AST conventions, styling, JSON parity, diagnostics, and layout telemetry.
- [Testing & Validators](docs/testing-and-validators.md) — Spec-driven development, `[Spec]` traceability, and the 4-gate validator harness.
- [Roadmap](docs/roadmap.md) — Vertical milestones (M0–M7) and explicit non-goals.
- [Specifications](docs/specs/README.md) — Requirement IDs, spec format, and traceability matrix.

## Quick Commands

```bash
dotnet build SmartPdf.slnx
dotnet test tests/SmartPdf.Tests/SmartPdf.Tests.csproj
dotnet test tests/SmartPdf.Conformance/SmartPdf.Conformance.csproj
```
