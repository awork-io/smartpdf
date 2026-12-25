# SmartPdf

**A 100% pure managed .NET PDF creation library — declarative AST, compact JSON parity, and validator-verified coverage of modern PDF & e-invoice standards.**

- **Zero native dependencies:** Pure .NET BCL (no SkiaSharp, HarfBuzz, Chromium, PDFium, or QPDF at runtime). Works out of the box on Linux/Alpine, macOS, Windows, Docker scratch, **NativeAOT**, and **Blazor WebAssembly**.
- **Permissive open source:** **Apache-2.0** licensed (engine, SVG, e-invoicing, signatures) with optional OFL default fonts. Zero AGPL or commercial revenue-threshold dependencies.
- **Built for humans and AI agents:** Immutable C# `record` AST with `[...]` collection expressions, 1:1 compact JSON Schema parity, structured JSON Pointer diagnostics, and programmatic `LayoutReport` telemetry.
- **Standards verified by real validators:** Continuously checked in CI against **7 independent external validators** (`veraPDF`, `Mustang`, `qpdf`, `hb-shape`, `pdfsig`, `pdftotext`, `mutool`).

---

## Quick Start

### C# (Zero Config — Bundled Noto Sans Regular, Bold & Italic)

```csharp
using SmartPdf;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;

var doc = new PdfDocument
{
    Title = "Hello SmartPdf",
    Language = "en-US",
    Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
    Sections =
    [
        new Section
        {
            Content =
            [
                new Heading(1, "Hello SmartPdf"),
                new Paragraph(["Pure managed .NET — ", new Strong("PDF/A-2b + PDF/UA-1"), " out of the box."]),
            ],
        },
    ],
};

doc.Save("hello.pdf"); // or: var result = doc.Render(); result.WriteTo(stream);
```

### Compact JSON (Byte-Identical Output via `Pdf.RenderJson`)

```json
{
  "title": "Hello SmartPdf",
  "language": "en-US",
  "conformance": ["PdfA2b", "PdfUA1"],
  "sections": [{
    "content": [
      { "type": "heading", "level": 1, "text": "Hello SmartPdf" },
      { "type": "paragraph", "inlines": ["Pure managed .NET — ", { "type": "strong", "inlines": ["SmartPdf"] }, "."] }
    ]
  }]
}
```

> In JSON mode, external resource loading (`file` / `http`) is **denied by default** (`DenyAllResourceResolver`) so untrusted or agent-generated JSON cannot read local files or URLs.

---

### Existing PDFs: Merge, Split, Extract & Stamp

```csharp
using SmartPdf;
using SmartPdf.Core.Model;

var invoice = File.ReadAllBytes("invoice.pdf");
var terms = File.ReadAllBytes("terms.pdf");

var merged = Pdf.Merge(invoice, terms); // links and bookmarks come along
merged.Save("bundle.pdf");

Pdf.ExtractPages(merged.Pdf, 4, 1).Save("pages-4-and-1.pdf"); // 1-based, any order
var pages = Pdf.Split(merged.Pdf).Pages;                       // one PDF per page

var watermark = new Positioned(new Paragraph("CONFIDENTIAL") { Style = new TextStyle { FontSize = 64, Color = Color.Parse("#DC262640") } })
{
    Anchor = Anchor.Center, Rotation = -40,
};
Pdf.Stamp(invoice, watermark).Save("invoice-confidential.pdf");
Pdf.Stamp(invoice, (page, count) => new Positioned(new Paragraph($"Page {page} of {count}")) { Anchor = Anchor.BottomRight, X = 24, Y = 16, Width = 80 })
    .Save("invoice-numbered.pdf");
```

Operations never throw for bad files: check `Succeeded` and `Diagnostics`. Merge, split and extract do not carry tags, form fields (they are flattened), attachments or PDF/A identification over; `Stamp` keeps everything. Encrypted input is not supported. See [DOC-004](docs/specs/document/DOC-004-merge-split-stamp.md).

### Factur-X / ZUGFeRD on Existing PDFs

Turn an invoice PDF from another system (for example a billing provider) into a PDF/A-3b hybrid invoice:

```csharp
using SmartPdf;
using SmartPdf.Core.Model;

var original = File.ReadAllBytes("invoice.pdf");
var xml = File.ReadAllBytes("factur-x.xml"); // your CII XML, or CiiXmlWriter.Write from SmartPdf.EInvoice

var result = Pdf.AttachFacturX(original, xml, FacturXConformanceLevel.EN16931);
if (result.Succeeded)
{
    result.Save("invoice-facturx.pdf");
}

var read = Pdf.ReadFacturX(result.Pdf);    // Profile, FileName and the exact XML bytes
var problems = Pdf.CheckPdfA3b(original);  // why a file is not PDF/A-3b, without external tools
```

`AttachFacturX` sets the missing Print flag on link annotations, adds the XMP metadata and the sRGB output intent, and checks the result. It cannot embed missing fonts or convert colours: such a source gives `Succeeded == false` with diagnostics. `CheckPdfA3b` covers the common failures, not all of ISO 19005-3; use veraPDF to certify. See [DOC-005](docs/specs/document/DOC-005-existing-pdf-facturx.md).

---

## Packages

| Package | License | Purpose | AOT / WASM |
|---|---|---|---|
| **`SmartPdf`** | Apache-2.0 | Zero-config entry point (`doc.Save`, `doc.Render`, `Pdf.RenderJson`) bundling Core + Default Fonts + SVG; `Image` takes JPEG, PNG and SVG | AOT + WASM |
| **`SmartPdf.Core`** | Apache-2.0 | Pure BCL PDF engine: COS, TTF/CFF subsetting, OpenType/BiDi shaping, PNG/JPEG, layout, PDF/A, PDF/UA, AcroForms, AES-256 | AOT + WASM |
| **`SmartPdf.Barcodes`** | Apache-2.0 | Pure-C# vector QR codes (ISO/IEC 18004 v1–40, SEPA/EPC GiroCode), Code 128, and EAN-13 (`ToSvg` / `ToVectorGraphic`) | AOT + WASM |
| **`SmartPdf.Fonts.Default`** | Apache-2.0 + OFL-1.1 | Bundled Noto Sans Regular, Bold & Italic (`DefaultFonts`) | AOT + WASM |
| **`SmartPdf.EInvoice`** | Apache-2.0 | ZUGFeRD 2.3 / Factur-X 1.0 (EN 16931) & XRechnung 3.0 UN/CEFACT CII XML + `doc.WithEInvoice(invoice)` | AOT + WASM |
| **`SmartPdf.Svg`** | Apache-2.0 | Pure-C# SVG-to-vector PDF Form XObject importer. Part of `SmartPdf`; with `SmartPdf.Core` use `RenderOptions.WithSvg()` | AOT + WASM |
| **`SmartPdf.Signatures`** | Apache-2.0 | PAdES B-B detached CMS digital signatures via incremental updates (`PdfSigner.Sign`) | AOT *(non-WASM)* |

---

## Feature & Standard Coverage

| Area | Capabilities |
|---|---|
| **PDF Core** | PDF 1.7 & 2.0, deterministic byte output, Flate streams, placeholder patching, incremental updates, pure-C# AES-256 encryption (V=5 / R=6) |
| **Reading** | `CosReader` opens existing unencrypted PDFs (classic and compressed cross-references, object streams, incremental updates) and lists pages, boxes, resources and content streams. No text extraction |
| **Existing PDFs** | `Merge`, `Split`, `ExtractPages` (reorder) and `Stamp` (watermarks, headers, footers, page numbers) with the same layout blocks; only reachable objects are written, and the result can be signed; `AttachFacturX`, `ReadFacturX` and `CheckPdfA3b` for invoices that already exist |
| **Archival & Accessibility** | **PDF/A-2b, PDF/A-3b, PDF/A-4**, **PDF/UA-1, PDF/UA-2** (automatic semantic `StructTreeRoot`, `ParentTree`, `BDC`/`EMC`, `/Artifact` headers/footers, CC0 sRGB ICC `OutputIntent`, XMP + extension schemas) |
| **E-Invoicing** | `SmartPdf.EInvoice` generates **ZUGFeRD 2.3 / Factur-X 1.0** CII XML (`Minimum`, `BasicWL`, `Basic`, `EN16931`) and **XRechnung 3.0**, Mustang-validated. `SmartPdf.Core` writes the `/AF` embedded file, `fx:` XMP and PDF/A-3b for these and also for `Extended` XML that you supply yourself |
| **Typography & Text** | Pure-C# TrueType (`glyf`) & CFF/OTF (`CIDFontType0`) parsing & subsetting, Type0/`Identity-H` + `ToUnicode` + `/ActualText`, OpenType `GDEF`/`GSUB`/`GPOS` (kerning, ligatures, mark attachment, contextual lookups), Unicode 18 UAX #14 line break, UAX #29 graphemes, UAX #9 BiDi (Hebrew & Arabic) |
| **Layout & Rich Docs** | Immutable Fragment Tree, multi-pass pagination (`PageNumber`/`PageCount`, `KeepTogether`, `KeepWithNext`, `BreakBefore`, `PageBreak`), `Theme.Styles` + `FontWeight`, rounded cards/borders/opacity, multi-page `Table`s with repeating `HeaderRows` & `TH` scope, `List`s, clickable `Link`s, automatic `Outline` bookmarks |
| **Forms, Images & Vector** | Accessible **AcroForms** (`TextField`, `CheckBox`, `Dropdown` with `/AP` appearance streams), pure-C# **JPEG** passthrough (EXIF, CMYK, ICC) & **PNG** (`/SMask` alpha, 16-bit, `tRNS`), pure-C# **SVG** images (`new Image("logo")`) as crisp vector Form XObjects |
| **Digital Signatures** | **PAdES B-B** (`ETSI.CAdES.detached`, ESSCertIDv2, RSA & ECDSA, multi-signature incremental updates) |

---

## Built for AI Coding Agents

- **Official Agent Skill:** Drop [`skills/smartpdf/`](skills/smartpdf/SKILL.md) into your project's `.agents/skills/` so Claude Code, Codex, Gemini/Antigravity, or Cursor immediately knows SmartPdf's AST, JSON shorthand, e-invoicing, and compliance rules.
- **Published JSON Schema:** [`schema/smartpdf.schema.json`](schema/smartpdf.schema.json) (generated from C# records and drift-tested in CI).
- **Actionable Diagnostics & Telemetry:** `doc.Render()` never throws on document errors — it returns `Diagnostics` with exact JSON Pointer paths (`/sections/0/content/2`) and `FixHint`s, plus `LayoutReport` bounding boxes and overflow flags so agents can self-correct in one turn.

---

## Validator-Driven Quality

Every spec requirement in [`docs/specs/`](docs/specs/STATUS.md) is linked to tests via `[Spec("AREA-NNN/Rn")]` and verified in Docker against pinned external validators (test-only, never runtime dependencies):

| Validator | What it proves |
|---|---|
| **`veraPDF 1.30.4`** | 0 failed rules for PDF/A-2b, PDF/A-3b, PDF/A-4, PDF/UA-1, PDF/UA-2 (including negative preflight tests) |
| **`Mustang 2.27.0`** | Full ZUGFeRD / Factur-X EN 16931 & XRechnung 3.0 validation (PDF/A-3b + XMP + XSD + Schematron) |
| **`qpdf`** | Structural validity (exit 0, 0 warnings), AES-256 `--decrypt` & `--show-encryption`, `/AF` extraction |
| **`hb-shape 8.3.0`** | Exact glyph ID, advance, offset, and cluster parity across Latin, Greek, Cyrillic, Hebrew, and Arabic |
| **`pdfsig` (Poppler)** | Cryptographic PAdES B-B signature & tamper-detection validation |
| **`pdftotext` & `mutool`** | Verbatim Unicode extraction (`ToUnicode` + `/ActualText`) and visual pixel verification |

---

## Development & Verification

```bash
# Build & run fast unit + architecture + traceability tests
dotnet build SmartPdf.slnx --configuration Release
dotnet test tests/SmartPdf.Tests/SmartPdf.Tests.csproj --configuration Release --no-build

# Run full external validator conformance suite in pinned Docker image
docker build -t smartpdf-validators -f tools/validators/Dockerfile .
docker run --rm -v "$(pwd):/workspace" smartpdf-validators \
  dotnet test tests/SmartPdf.Conformance/SmartPdf.Conformance.csproj --configuration Release
```

## Documentation

- [TODO.md](TODO.md) — Milestone history, active queue, and handoff notes
- [AGENTS.md](AGENTS.md) — Contributor & AI agent invariants and Definition of Done
- [Architecture](docs/architecture.md) — Single-core namespace DAG and rendering pipeline
- [API Design](docs/api-design.md) — Declarative AST, styling, JSON parity, diagnostics, and telemetry
- [Testing & Validators](docs/testing-and-validators.md) — Spec traceability and 4-gate validator harness
- [Specifications](docs/specs/STATUS.md) — Requirement-by-requirement traceability matrix
- [Agent Skill](skills/smartpdf/SKILL.md) — Ready-to-use skill for coding agents

## License

Licensed under the [Apache License, Version 2.0](LICENSE). Bundled third-party data (CC0 sRGB ICC profile, Unicode UCD tables, and OFL fonts in `SmartPdf.Fonts.Default`) is attributed in [NOTICE](NOTICE).
